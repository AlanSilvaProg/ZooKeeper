using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class Build {
  public static void Run() {
    int code = 1;
    try {
      var wt = NamedBuildTarget.WebGL;
      PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
      PlayerSettings.WebGL.decompressionFallback = true;
      PlayerSettings.WebGL.template = "PROJECT:ZooKeeper";
      PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
      PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
      PlayerSettings.WebGL.dataCaching = false;
      PlayerSettings.WebGL.wasm2023 = true;
      PlayerSettings.stripEngineCode = true;
      PlayerSettings.SetManagedStrippingLevel(wt, ManagedStrippingLevel.High);
      PlayerSettings.SetIl2CppCodeGeneration(wt, Il2CppCodeGeneration.OptimizeSize);
      UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;
      PlayerSettings.SplashScreen.show = false;
      PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
      PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });

      foreach (var o in AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")) {
        if (o == null) continue;
        var so = new SerializedObject(o);
        var p = so.FindProperty("m_AlwaysIncludedShaders");
        if (p != null) { p.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); Debug.Log("Emptied always-included shaders"); }
      }
      AssetDatabase.SaveAssets();

      EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
      EditorUserBuildSettings.development = false;
      if (Environment.GetEnvironmentVariable("ZK_NO_VISITORS") == "1") DisableVisitors();
      var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
        scenes = new[] { "Assets/Scenes/Main.unity" },
        locationPathName = "Build", target = BuildTarget.WebGL, options = BuildOptions.None });
      Debug.Log("BUILD RESULT: " + r.summary.result + " errors=" + r.summary.totalErrors + " size=" + r.summary.totalSize);
      code = r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    } catch (Exception e) { Debug.LogError("BUILD EXCEPTION: " + e); }
    EditorApplication.Exit(code);
  }

  static void DisableVisitors() {
    var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
    int count = 0;
    foreach (var c in UnityEngine.Object.FindObjectsByType<VisitorControl>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
      c.gameObject.SetActive(false);
      count++;
    }
    foreach (var v in UnityEngine.Object.FindObjectsByType<Visitor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
      v.gameObject.SetActive(false);
      count++;
    }
    EditorSceneManager.MarkSceneDirty(scene);
    EditorSceneManager.SaveScene(scene);
    Debug.Log("disabled " + count + " visitors");
  }
}
