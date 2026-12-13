using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TweenAnimation))]
public class TweenAnimationEditor : Editor
{
    private TweenAnimation _tween;
    private bool _captured;
    private Vector3 _pos;
    private Quaternion _rot;
    private Vector3 _scale;
    private bool _previewing;
    private double _lastTime;
    private float _scrub;

    private void OnEnable()
    {
        _tween = (TweenAnimation)target;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        AssemblyReloadEvents.beforeAssemblyReload += EndPreview;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= EndPreview;
        EndPreview();
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) EndPreview();
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (Application.isPlaying)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Play")) _tween.Play();
                if (GUILayout.Button("Stop")) _tween.Stop();
            }
            return;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Play")) StartPreview();
            if (GUILayout.Button("Stop")) EndPreview();
        }

        EditorGUI.BeginChangeCheck();
        float t = EditorGUILayout.Slider("Preview", _scrub, 0f, 1f);
        if (EditorGUI.EndChangeCheck())
        {
            StopRunning();
            Capture();
            if (!_tween.IsPlaying) _tween.Play(); // captures the tween's base from the untouched transform
            _scrub = t;
            _tween.Evaluate(t);
            Refresh();
        }
        if (GUILayout.Button("Reset"))
        {
            EndPreview();
            _scrub = 0f;
        }
    }

    private void Capture()
    {
        if (_captured) return;
        Transform tr = _tween.transform;
        _pos = tr.localPosition;
        _rot = tr.localRotation;
        _scale = tr.localScale;
        _captured = true;
    }

    private void StartPreview()
    {
        StopRunning();
        if (_captured) Restore();
        Capture();
        _tween.Play();
        _previewing = true;
        _lastTime = EditorApplication.timeSinceStartup;
        EditorApplication.update += OnUpdate;
        Refresh();
    }

    private void StopRunning()
    {
        if (!_previewing) return;
        EditorApplication.update -= OnUpdate;
        _previewing = false;
    }

    private void OnUpdate()
    {
        if (_tween == null) { EndPreview(); return; }
        double now = EditorApplication.timeSinceStartup;
        float dt = (float)(now - _lastTime);
        _lastTime = now;
        _tween.Tick(dt);
        if (!_tween.IsPlaying)
        {
            EndPreview();
            return;
        }
        Refresh();
    }

    private void EndPreview()
    {
        StopRunning();
        if (_tween != null)
        {
            _tween.Stop();
            if (_captured) Restore();
        }
        _captured = false;
        Refresh();
    }

    private void Restore()
    {
        Transform tr = _tween.transform;
        tr.localPosition = _pos;
        tr.localRotation = _rot;
        tr.localScale = _scale;
    }

    private void Refresh()
    {
        SceneView.RepaintAll();
        Repaint();
    }
}
