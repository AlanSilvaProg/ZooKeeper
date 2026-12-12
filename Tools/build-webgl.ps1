<#
  Builds the WebGL playable from a COPY of the project that does NOT contain the MCP for Unity package.
  Why: the MCP package declares module dependencies (UIElements, etc.) that end up in the WebGL player and
  push the build over 5 MB. The source project is never modified, except for the final output folder
  <project>\Build\WebGL_<timestamp>.

  Usage:  powershell -File Tools\build-webgl.ps1            (or: bash Tools/build-webgl.sh)
  Exit codes: 0 ok, 1 generic failure, 2 another build running, 3 Unity not found, 4 copy failed,
              5 manifest references MCP, 6 Unity build failed, 7 output missing.
  ASCII only on purpose (Windows PowerShell 5.1 reads BOM-less files as ANSI).
#>
param(
  [string]$UnityPath = '',
  [string]$CopyDir = (Join-Path $env:LOCALAPPDATA 'ZooKeeperBuild\copy'),
  [string]$StatusFile = (Join-Path $env:LOCALAPPDATA 'ZooKeeperBuild\status.json')
)

$ErrorActionPreference = 'Stop'
$LimitBytes = 5000000
$Project = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$WorkRoot = Join-Path $env:LOCALAPPDATA 'ZooKeeperBuild'
$LockFile = Join-Path $WorkRoot 'build.lock'
$LogFile = Join-Path $CopyDir 'build.log'
New-Item -ItemType Directory -Force -Path $WorkRoot | Out-Null
New-Item -ItemType Directory -Force -Path (Split-Path $StatusFile) | Out-Null

# ---------- status file ----------
$script:st = [ordered]@{
  stage = 'start'; progress = 0.0; message = ''; output = ''; totalBytes = 0; limitBytes = $LimitBytes
  headroom = 0; overLimit = $false; result = 'running'; error = ''; logPath = $LogFile; startedAt = (Get-Date).ToString('s')
  pid = $PID
}
function Write-Status {
  $tmp = $StatusFile + '.tmp'
  $json = $script:st | ConvertTo-Json -Compress
  [IO.File]::WriteAllText($tmp, $json, (New-Object Text.UTF8Encoding($false)))
  Move-Item -Force -LiteralPath $tmp -Destination $StatusFile
}
function Set-Stage([string]$stage, [double]$p, [string]$msg) {
  if ($p -lt $script:st.progress) { $p = $script:st.progress }   # never go backwards
  $script:st.stage = $stage; $script:st.progress = [math]::Round([math]::Min($p, 1.0), 3); $script:st.message = $msg
  Write-Status
  Write-Host ("[{0,3}%] {1}: {2}" -f [int]($script:st.progress * 100), $stage, $msg)
}
function Fail([int]$code, [string]$msg) {
  $script:st.result = 'failed'; $script:st.error = $msg; $script:st.stage = 'failed'; $script:st.message = $msg
  Write-Status
  Write-Host "FAILED ($code): $msg" -ForegroundColor Red
  $script:exitCode = $code
  throw [System.OperationCanceledException]::new($msg)
}

# ---------- lock (before touching the status file, so a refused run does not clobber a live build) ----------
if (Test-Path $LockFile) {
  $old = 0
  [int]::TryParse(((Get-Content $LockFile -ErrorAction SilentlyContinue) -join '').Trim(), [ref]$old) | Out-Null
  if ($old -gt 0 -and (Get-Process -Id $old -ErrorAction SilentlyContinue)) {
    Write-Host "Another build is already running (PID $old). Refusing." -ForegroundColor Red
    exit 2
  }
}
Set-Content -Path $LockFile -Value $PID
$script:exitCode = 0
$unityProc = $null

try {
  Write-Status
  # ---------- Unity path ----------
  if (-not $UnityPath) {
    $ver = ((Get-Content (Join-Path $Project 'ProjectSettings\ProjectVersion.txt')) | Where-Object { $_ -match '^m_EditorVersion:' }) -replace 'm_EditorVersion:\s*', ''
    $UnityPath = "C:\Program Files\Unity\Hub\Editor\$($ver.Trim())\Editor\Unity.exe"
  }
  if (-not (Test-Path $UnityPath)) { Fail 3 "Unity not found at $UnityPath" }

  # ---------- 1. copy ----------
  Set-Stage 'copying' 0.01 'Copiando projeto (sem MCP)'
  New-Item -ItemType Directory -Force -Path $CopyDir | Out-Null
  foreach ($d in 'Assets', 'Packages', 'ProjectSettings') {
    & robocopy (Join-Path $Project $d) (Join-Path $CopyDir $d) /MIR /NFL /NDL /NJH /NJS /NP /R:2 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { Fail 4 "robocopy failed for $d (code $LASTEXITCODE)" }
  }
  $global:LASTEXITCODE = 0

  # ---------- 2/3. strip MCP, verify ----------
  Set-Stage 'copying' 0.05 'Removendo MCP da copia'
  Remove-Item -Recurse -Force -ErrorAction SilentlyContinue (Join-Path $CopyDir 'Packages\com.coplaydev.unity-mcp')
  Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $CopyDir 'Packages\packages-lock.json')
  if (Test-Path (Join-Path $CopyDir 'Packages\com.coplaydev.unity-mcp')) { Fail 4 'Could not remove MCP package from the copy' }
  $manifest = Get-Content (Join-Path $CopyDir 'Packages\manifest.json') -Raw
  if ($manifest -match '(?i)coplaydev|unity-mcp') { Fail 5 'manifest.json still references the MCP package; refusing to build' }

  # ---------- 4. clean old build ----------
  Remove-Item -Recurse -Force -ErrorAction SilentlyContinue (Join-Path $CopyDir 'Build')
  Remove-Item -Force -ErrorAction SilentlyContinue $LogFile

  # ---------- 5. Unity ----------
  Set-Stage 'unity' 0.07 'Iniciando Unity em batchmode'
  $unityArgs = @('-batchmode', '-quit', '-nographics', '-silent-crashes', '-projectPath', "`"$CopyDir`"",
            '-buildTarget', 'WebGL', '-executeMethod', 'Build.Run', '-logFile', "`"$LogFile`"")
  $unityProc = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -PassThru -WindowStyle Hidden
  $null = $unityProc.Handle   # cache handle so ExitCode is readable

  $pos = 0L; $carry = ''; $tick = Get-Date; $started = Get-Date; $last = ''
  $rxProg = [regex]'^\[\s*(\d+)/(\d+)\s+\d+s\]'
  $reachedCpp = $false
  function Read-Log {
    if (-not (Test-Path $LogFile)) { return @() }
    try {
      $fs = New-Object IO.FileStream($LogFile, 'Open', 'Read', 'ReadWrite,Delete')
      try {
        if ($fs.Length -le $script:pos) { return @() }
        $fs.Seek($script:pos, 'Begin') | Out-Null
        $buf = New-Object byte[] ($fs.Length - $script:pos)
        $n = $fs.Read($buf, 0, $buf.Length); $script:pos += $n
        $text = $script:carry + [Text.Encoding]::UTF8.GetString($buf, 0, $n)
      } finally { $fs.Dispose() }
    } catch { return @() }
    $lines = $text -split "`n"
    $script:carry = $lines[-1]
    if ($lines.Count -le 1) { return @() }
    return $lines[0..($lines.Count - 2)]
  }
  while ($true) {
    foreach ($line in (Read-Log)) {
      if ($line.Length -gt 400) { $line = $line.Substring(0, 400) }
      if ($line -match 'Done resolving packages') { Set-Stage 'packages' 0.10 'Pacotes resolvidos' }
      elseif ($line -match 'Application\.AssetDatabase Initial Refresh Start') { Set-Stage 'import' 0.12 'Importando assets' }
      elseif ($line -match 'DisplayProgressbar: Compiling Scripts') { Set-Stage 'compile' 0.15 'Compilando scripts' }
      elseif ($line -match 'Application\.AssetDatabase Initial Refresh End') { Set-Stage 'import' 0.20 'Assets prontos' }
      elseif ($line -match 'BuildPlayer: start building target') { Set-Stage 'player' 0.22 'Iniciando build do player WebGL' }
      elseif ($line -match '^\[\s*\d+/\d+\s+\d+s\] UnityLinker') { Set-Stage 'player' 0.28 'Stripping de codigo (UnityLinker)' }
      elseif ($line -match 'IL2CPP_CodeGen|il2cpp\.exe --convert-to-cpp') { Set-Stage 'il2cpp' 0.32 'IL2CPP: convertendo C# para C++' }
      elseif ($line -match 'DisplayProgressbar: Incremental Player Build') { Set-Stage 'player' 0.25 'Build incremental do player' }
      elseif ($line -match '^\[\s*\d+/\d+\s+\d+s\] Brotli .*\.wasm\.br' -and $reachedCpp) { Set-Stage 'compression' 0.95 'Brotli do wasm concluido' }
      elseif ($reachedCpp -and $line -match '^\[(BUSY|\s*\d+/\d+)\s+\d+s\] Brotli') { Set-Stage 'compression' 0.88 'Compressao Brotli' }
      elseif ($line -match '^BUILD RESULT:') { Set-Stage 'finishing' 0.97 $line.Trim() }
      else {
        $m = $rxProg.Match($line)
        if ($m.Success -and [int]$m.Groups[2].Value -ge 100 -and $script:st.progress -ge 0.22) {
          $reachedCpp = $true
          $f = [double]$m.Groups[1].Value / [double]$m.Groups[2].Value
          if ($f -lt 0.9) { Set-Stage 'il2cpp' (0.35 + 0.5 * $f) ("Compilando C++ / linkando wasm ({0}/{1})" -f $m.Groups[1].Value, $m.Groups[2].Value) }
          else { Set-Stage 'il2cpp' (0.35 + 0.5 * $f) ("Linkando wasm e empacotando ({0}/{1})" -f $m.Groups[1].Value, $m.Groups[2].Value) }
        }
      }
    }
    if ($unityProc.HasExited) { foreach ($l in (Read-Log)) { if ($l -match '^BUILD RESULT:') { Set-Stage 'finishing' 0.97 $l.Trim() } }; break }
    if (((Get-Date) - $tick).TotalSeconds -ge 2) {   # heartbeat with elapsed time
      $tick = Get-Date
      $el = [int]((Get-Date) - $started).TotalSeconds
      $script:st.message = ($script:st.message -replace ' \[\d+s\]$', '') + " [${el}s]"
      Write-Status
    }
    Start-Sleep -Milliseconds 500
  }
  $code = $unityProc.ExitCode
  if ($code -ne 0) {
    $tailErr = ''
    if (Test-Path $LogFile) { $tailErr = (Select-String -Path $LogFile -Pattern 'error CS|BUILD EXCEPTION|BUILD RESULT' | Select-Object -Last 3 | ForEach-Object { $_.Line.Trim() }) -join ' | ' }
    Fail 6 "Unity exited with code $code. $tailErr"
  }

  # ---------- 6. publish output ----------
  $out = Join-Path $CopyDir 'Build'
  if (-not (Test-Path (Join-Path $out 'Build')) -or -not (Get-ChildItem (Join-Path $out 'Build') -Filter '*.wasm*' -ErrorAction SilentlyContinue)) {
    Fail 7 "Build output missing in $out"
  }
  Set-Stage 'publish' 0.98 'Copiando build para o projeto'
  $dest = Join-Path $Project ('Build\WebGL_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
  & robocopy $out $dest /E /NFL /NDL /NJH /NJS /NP /R:2 /W:1 | Out-Null
  if ($LASTEXITCODE -ge 8) { Fail 4 "robocopy of output failed (code $LASTEXITCODE)" }
  $global:LASTEXITCODE = 0

  $files = Get-ChildItem $dest -Recurse -File
  $total = ($files | Measure-Object Length -Sum).Sum
  $head = $LimitBytes - $total
  $lines = @("ZooKeeper WebGL build - $(Get-Date -Format 's')", "Output: $dest", '')
  foreach ($f in $files) { $lines += ('{0,12:N0}  {1}' -f $f.Length, $f.FullName.Substring($dest.Length + 1)) }
  $lines += ''
  $lines += ('{0,12:N0}  TOTAL' -f $total)
  $lines += ('{0,12:N0}  limit' -f $LimitBytes)
  if ($head -ge 0) { $lines += ('{0,12:N0}  headroom' -f $head) } else { $lines += ('{0,12:N0}  OVER LIMIT' -f (-$head)) }
  [IO.File]::WriteAllLines((Join-Path $dest 'size_report.txt'), $lines, (New-Object Text.UTF8Encoding($false)))

  $script:st.output = $dest; $script:st.totalBytes = [int64]$total; $script:st.headroom = [int64]$head; $script:st.overLimit = ($head -lt 0)
  $script:st.result = 'success'
  Set-Stage 'done' 1.0 'Concluido'
  Write-Host ($lines -join "`n")
  if ($head -lt 0) { Write-Host 'OVER LIMIT' -ForegroundColor Yellow }
}
catch [System.OperationCanceledException] { }   # Fail() already recorded the error
catch {
  $script:exitCode = 1
  $script:st.result = 'failed'; $script:st.error = $_.Exception.Message; $script:st.stage = 'failed'
  Write-Status
  Write-Host "FAILED: $($_.Exception.Message)" -ForegroundColor Red
}
finally {
  if ($unityProc -and -not $unityProc.HasExited) { & taskkill /PID $unityProc.Id /T /F | Out-Null }
  Remove-Item -Force -ErrorAction SilentlyContinue $LockFile
}
exit $script:exitCode
