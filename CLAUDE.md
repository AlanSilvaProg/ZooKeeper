# ZooKeeper notes

## Build: ALWAYS without the MCP (5 MB limit)
- The final WebGL build must stay under 5,000,000 bytes. A plain build of this project measured **5,988,871 bytes** (over the limit).
- The cause is the module dependencies the MCP for Unity package declares (animation, imageconversion, physics, physics2d, uielements, screencapture, unitywebrequest, plus newtonsoft-json and test-framework). While the package is in the project, those modules are installed and end up in the WebGL player (mainly UIElementsModule). Without it the build measured about 3.54 MB.
- So never do a plain build (File > Build Settings, `Build.Run` directly in this project, etc.). Use one of:
  - Unity menu **ZooKeeper > Build WebGL (sem MCP)** (`Assets/Editor/BuildWebGLMenu.cs`): shows progress, opens the output folder when finished and reports size and headroom.
  - Terminal: `powershell -File Tools/build-webgl.ps1` or `bash Tools/build-webgl.sh`.
- What the pipeline does: mirrors Assets/Packages/ProjectSettings into `%LOCALAPPDATA%\ZooKeeperBuild\copy` (persistent, its Library is a cache), deletes `Packages/com.coplaydev.unity-mcp` and `packages-lock.json` in the copy, runs Unity batchmode `Build.Run` there, then copies the result to `Build/WebGL_<timestamp>` in this project with a `size_report.txt`. The source project is not modified (only `Build/` gets the output). Status goes to `%LOCALAPPDATA%\ZooKeeperBuild\status.json`, Unity log to `...\copy\build.log`.
- Run a result locally: `python Build/serve.py WebGL_<timestamp>` then open http://127.0.0.1:8811/index.html (serve.py adds the Brotli header).

## MCP for Unity Runtime asmdef is Editor-only (harmless, keep it)
- `Packages/com.coplaydev.unity-mcp/Runtime/MCPForUnity.Runtime.asmdef` has `"includePlatforms": ["Editor"]`. This does NOT by itself keep the build under 5 MB (the package's module dependencies are what weigh, see above); it is only kept so the MCP code is never in a player.
- Updating or reinstalling the package overwrites it: re-apply it afterwards.
