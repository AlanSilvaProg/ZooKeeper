using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RevealSystem))]
public class RevealSystemEditor : Editor
{
    private struct Saved
    {
        public Transform Target;
        public Vector3 Pos;
        public Quaternion Rot;
        public Vector3 Scale;
    }

    private readonly List<TweenAnimation> _tweens = new List<TweenAnimation>();
    private readonly List<Saved> _saved = new List<Saved>();
    private bool _active;
    private bool _running;
    private double _lastTime;
    private float _scrub;

    private void OnEnable()
    {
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
            if (GUILayout.Button("Play Reveal")) ((RevealSystem)target).RevealSequence();
            return;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Play Reveal")) StartPreview();
            if (GUILayout.Button("Stop")) EndPreview();
        }

        float total = TotalDuration();
        EditorGUI.BeginChangeCheck();
        float t = EditorGUILayout.Slider("Preview", _scrub, 0f, total);
        if (EditorGUI.EndChangeCheck())
        {
            StopRunning();
            Begin();
            _scrub = t;
            foreach (TweenAnimation tween in _tweens) tween.EvaluateAt(t);
            Refresh();
        }
        if (GUILayout.Button("Reset"))
        {
            EndPreview();
            _scrub = 0f;
        }
    }

    private void Collect()
    {
        _tweens.Clear();
        SerializedProperty array = serializedObject.FindProperty("_revealTween");
        for (int i = 0; i < array.arraySize; i++)
        {
            TweenAnimation tween = array.GetArrayElementAtIndex(i).objectReferenceValue as TweenAnimation;
            if (tween != null && !_tweens.Contains(tween)) _tweens.Add(tween);
        }
    }

    private float TotalDuration()
    {
        serializedObject.Update();
        Collect();
        float total = 0f;
        foreach (TweenAnimation tween in _tweens) total = Mathf.Max(total, tween.TotalTime);
        return Mathf.Max(total, 0.01f);
    }

    private void Begin()
    {
        if (!_active)
        {
            serializedObject.Update();
            Collect();
            _saved.Clear();
            foreach (TweenAnimation tween in _tweens)
            {
                Transform tr = tween.transform;
                _saved.Add(new Saved { Target = tr, Pos = tr.localPosition, Rot = tr.localRotation, Scale = tr.localScale });
            }
            _active = true;
        }
        foreach (TweenAnimation tween in _tweens)
        {
            if (!tween.IsPlaying) tween.SetValue(Vector3.zero).Play();
        }
    }

    private void StartPreview()
    {
        StopRunning();
        if (_active) Restore();
        Begin();
        foreach (TweenAnimation tween in _tweens) tween.SetValue(Vector3.zero).Play();
        _running = true;
        _lastTime = EditorApplication.timeSinceStartup;
        EditorApplication.update += OnUpdate;
        Refresh();
    }

    private void StopRunning()
    {
        if (!_running) return;
        EditorApplication.update -= OnUpdate;
        _running = false;
    }

    private void OnUpdate()
    {
        double now = EditorApplication.timeSinceStartup;
        float dt = (float)(now - _lastTime);
        _lastTime = now;
        bool any = false;
        foreach (TweenAnimation tween in _tweens)
        {
            if (tween == null) continue;
            tween.Tick(dt);
            if (tween.IsPlaying) any = true;
        }
        if (!any)
        {
            EndPreview();
            return;
        }
        Refresh();
    }

    private void EndPreview()
    {
        StopRunning();
        foreach (TweenAnimation tween in _tweens)
        {
            if (tween != null) tween.Stop();
        }
        if (_active) Restore();
        _active = false;
        _saved.Clear();
        Refresh();
    }

    private void Restore()
    {
        foreach (TweenAnimation tween in _tweens)
        {
            if (tween != null) tween.Stop();
        }
        foreach (Saved s in _saved)
        {
            if (s.Target == null) continue;
            s.Target.localPosition = s.Pos;
            s.Target.localRotation = s.Rot;
            s.Target.localScale = s.Scale;
        }
    }

    private void Refresh()
    {
        SceneView.RepaintAll();
        Repaint();
    }
}
