#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Menu "ZooKeeper/Build WebGL (sem MCP)": runs Tools/build-webgl.ps1 hidden, mirrors its status file
/// into a Unity background task (Progress API) and opens the output folder when done.
/// Editor-only (Assets/Editor), never part of the player.
/// </summary>
public static class BuildWebGLMenu {
  const string KPid = "ZKBuild.Pid";
  const string KProgressId = "ZKBuild.ProgressId";
  const string KStatus = "ZKBuild.StatusFile";
  const string KStart = "ZKBuild.Start";

  [Serializable]
  class Status {
    public string stage; public float progress; public string message; public string output;
    public long totalBytes; public long limitBytes; public long headroom; public bool overLimit;
    public string result; public string error; public string logPath;
  }

  static Process s_proc;            // only valid until the next domain reload
  static double s_nextPoll;
  static bool s_subscribed;
  static bool s_cancelled;

  static string WorkRoot => Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "ZooKeeperBuild");
  static string LockFile => Path.Combine(WorkRoot, "build.lock");
  static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

  static bool Running => SessionState.GetInt(KPid, 0) != 0;

  [MenuItem("ZooKeeper/Build WebGL (sem MCP)")]
  public static void Build() {
    if (Running || IsLockHeld()) {
      EditorUtility.DisplayDialog("Build WebGL", "Já existe um build em andamento.", "OK");
      return;
    }
    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;   // cancelled
    AssetDatabase.SaveAssets();

    string script = Path.Combine(ProjectRoot, "Tools", "build-webgl.ps1");
    if (!File.Exists(script)) { EditorUtility.DisplayDialog("Build WebGL", "Script não encontrado:\n" + script, "OK"); return; }

    Directory.CreateDirectory(WorkRoot);
    string statusFile = Path.Combine(WorkRoot, "status.json");
    try { if (File.Exists(statusFile)) File.Delete(statusFile); } catch { }

    var psi = new ProcessStartInfo {
      FileName = "powershell.exe",
      Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -StatusFile \"" + statusFile + "\"",
      UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
      WorkingDirectory = ProjectRoot,
    };
    try { s_proc = Process.Start(psi); }
    catch (Exception e) { EditorUtility.DisplayDialog("Build WebGL", "Falha ao iniciar o PowerShell:\n" + e.Message, "OK"); return; }

    s_cancelled = false;
    int id = Progress.Start("Build WebGL (sem MCP)", "Iniciando...", Progress.Options.None);
    SessionState.SetInt(KPid, s_proc.Id);
    SessionState.SetInt(KProgressId, id);
    SessionState.SetString(KStatus, statusFile);
    SessionState.SetString(KStart, DateTime.Now.ToString("s"));
    Progress.RegisterCancelCallback(id, OnCancel);
    Subscribe();
    Debug.Log("[ZK Build] Iniciado (PID " + s_proc.Id + "). Log: " + Path.Combine(WorkRoot, "copy", "build.log"));
  }

  [MenuItem("ZooKeeper/Build WebGL (sem MCP)", true)]
  static bool BuildValidate() => !Running;

  // Re-attach after a domain reload (script recompile, entering play mode, ...).
  [InitializeOnLoadMethod]
  static void Reattach() {
    if (!Running) return;
    int id = SessionState.GetInt(KProgressId, -1);
    if (id < 0 || !Progress.Exists(id)) {
      id = Progress.Start("Build WebGL (sem MCP)", "Reconectando...", Progress.Options.None);
      SessionState.SetInt(KProgressId, id);
    }
    Progress.RegisterCancelCallback(id, OnCancel);
    Subscribe();
  }

  static void Subscribe() {
    if (s_subscribed) return;
    s_subscribed = true;
    EditorApplication.update += Poll;
  }

  static bool OnCancel() {
    s_cancelled = true;
    int pid = SessionState.GetInt(KPid, 0);
    if (pid != 0) {
      try {
        var k = Process.Start(new ProcessStartInfo("taskkill", "/PID " + pid + " /T /F") { CreateNoWindow = true, UseShellExecute = false });
        k?.WaitForExit(10000);
      } catch (Exception e) { Debug.LogWarning("[ZK Build] taskkill falhou: " + e.Message); }
    }
    try { if (File.Exists(LockFile)) File.Delete(LockFile); } catch { }
    return true;   // allow Unity to cancel the progress item
  }

  static bool IsLockHeld() {
    try {
      if (!File.Exists(LockFile)) return false;
      if (!int.TryParse(File.ReadAllText(LockFile).Trim(), out int pid)) return false;
      Process.GetProcessById(pid);
      return true;
    } catch { return false; }
  }

  static bool PidAlive(int pid) {
    try { var p = Process.GetProcessById(pid); return !p.HasExited; } catch { return false; }
  }

  static Status ReadStatus() {
    try {
      string f = SessionState.GetString(KStatus, "");
      if (!File.Exists(f)) return null;
      return JsonUtility.FromJson<Status>(File.ReadAllText(f).TrimStart('﻿'));
    } catch { return null; }   // file may be mid-replace; try again next tick
  }

  static void Poll() {
    if (EditorApplication.timeSinceStartup < s_nextPoll) return;
    s_nextPoll = EditorApplication.timeSinceStartup + 0.5;

    int pid = SessionState.GetInt(KPid, 0);
    int id = SessionState.GetInt(KProgressId, -1);
    if (pid == 0) { Unsubscribe(); return; }

    var st = ReadStatus();
    bool alive = PidAlive(pid);

    if (s_cancelled) { Finish(id, null, true); return; }

    if (st != null && st.result == "running" && alive) {
      if (id >= 0 && Progress.Exists(id))
        Progress.Report(id, Mathf.Clamp01(st.progress), Pretty(st.stage) + ": " + st.message);
      return;
    }
    if (st != null && st.result != "running") { Finish(id, st, false); return; }
    if (!alive) {   // script died without writing a final status
      int code = -1; try { if (s_proc != null) { s_proc.WaitForExit(2000); code = s_proc.ExitCode; } } catch { }
      Finish(id, new Status {
        result = "failed", stage = "failed", progress = 0,
        error = code == 2 ? "Outro build já estava em andamento (lock)." : "O script terminou sem relatar resultado (código " + code + ").",
        logPath = Path.Combine(WorkRoot, "copy", "build.log"),
      }, false);
    }
  }

  static string Pretty(string stage) {
    switch (stage) {
      case "copying": return "Copiando";
      case "unity": return "Iniciando Unity";
      case "packages": return "Pacotes";
      case "import": return "Importando assets";
      case "compile": return "Compilando scripts";
      case "player": return "Build do player";
      case "il2cpp": return "IL2CPP / wasm";
      case "compression": return "Compressão";
      case "finishing": return "Finalizando";
      case "publish": return "Publicando";
      case "done": return "Concluído";
      default: return stage;
    }
  }

  static void Unsubscribe() {
    EditorApplication.update -= Poll;
    s_subscribed = false;
  }

  static void Finish(int id, Status st, bool cancelled) {
    Unsubscribe();
    SessionState.EraseInt(KPid); SessionState.EraseInt(KProgressId);
    s_proc = null;

    if (cancelled) {
      if (id >= 0 && Progress.Exists(id)) Progress.Finish(id, Progress.Status.Canceled);
      Debug.LogWarning("[ZK Build] Cancelado pelo usuário.");
      return;
    }

    bool ok = st.result == "success";
    if (id >= 0 && Progress.Exists(id)) {
      Progress.Report(id, ok ? 1f : st.progress, ok ? "Concluído" : "Falhou");
      Progress.Finish(id, ok ? Progress.Status.Succeeded : Progress.Status.Failed);
    }

    if (ok) {
      string size = st.totalBytes.ToString("N0") + " bytes";
      string room = st.overLimit
        ? "ACIMA DO LIMITE (5.000.000) em " + (-st.headroom).ToString("N0") + " bytes"
        : "Folga até 5.000.000: " + st.headroom.ToString("N0") + " bytes";
      string folder = Path.GetFileName(st.output);
      string serve = "python Build\\serve.py " + folder;
      Debug.Log("[ZK Build] SUCESSO  total=" + size + "  " + room + "\nPasta: " + st.output + "\nRodar local: " + serve);
      try { Process.Start("explorer.exe", "\"" + st.output.Replace('/', '\\') + "\""); }   // opens the folder itself
      catch { EditorUtility.RevealInFinder(st.output); }
      string msg = "Total: " + size + "\n" + room + "\n\nPasta:\n" + st.output + "\n\nRodar localmente (na raiz do projeto):\n" + serve + "\n(abrir http://127.0.0.1:8811/index.html)";
      EditorApplication.delayCall += () => {
        if (!EditorUtility.DisplayDialog(st.overLimit ? "Build WebGL: ACIMA DO LIMITE" : "Build WebGL concluído", msg, "OK", "Copiar comando"))
          GUIUtility.systemCopyBuffer = serve;
      };
    } else {
      Debug.LogError("[ZK Build] FALHOU: " + st.error + "\nLog: " + st.logPath);
      string msg = "Erro: " + st.error + "\n\nLog:\n" + st.logPath;
      EditorApplication.delayCall += () => EditorUtility.DisplayDialog("Build WebGL falhou", msg, "OK");
    }
  }
}
#endif
