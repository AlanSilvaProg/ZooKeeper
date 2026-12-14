using System;
using UnityEngine;

public class TweenAnimation : MonoBehaviour
{
    [SerializeField] private TweenProperty _property = TweenProperty.SCALE;
    [SerializeField] private Vector3 _target = Vector3.one;
    [SerializeField] private float _duration = 0.25f;
    [SerializeField] private float _delay = 0f;
    [SerializeField] private AnimationCurve _curve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f));
    [SerializeField] private int _loops = 1;
    [SerializeField] private bool _useUnscaledTime;
    [SerializeField] private bool _playOnEnable;

    private Vector3 _start;
    private float _elapsed;
    private int _loopsDone;
    private bool _isPlaying;
    private Action _finishCallbacks;
    private CanvasGroup _canvasGroup;

    public bool IsPlaying => _isPlaying;
    public float TotalTime => _loops < 0 ? -1f : Mathf.Max(0f, _delay) + _duration * _loops;

    public event Action Completed;
    public event Action Looped;

    private void Awake()
    {
        if (!_playOnEnable) enabled = false;
    }

    private void OnEnable()
    {
        if (_playOnEnable && Application.isPlaying && !_isPlaying) Play();
    }

    private void OnDisable() => _isPlaying = false;

    public TweenAnimation Play()
    {
        if (!_isPlaying) _start = GetValue();
        _elapsed = -Mathf.Max(0f, _delay);
        _loopsDone = 0;
        _isPlaying = true;
        if (Application.isPlaying) enabled = true;
        if (_elapsed < 0f) Apply(_start);
        else Evaluate(0f);
        return this;
    }

    public TweenAnimation SetValue(Vector3 value)
    {
        Apply(value);
        return this;
    }

    public TweenAnimation AddFinishCallBack(Action callback)
    {
        _finishCallbacks += callback;
        return this;
    }

    public void Stop()
    {
        _finishCallbacks = null;
        _isPlaying = false;
        if (Application.isPlaying) enabled = false;
    }

    private void Update() => Tick(_useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);

    public void Tick(float deltaTime)
    {
        if (!_isPlaying) return;
        _elapsed += deltaTime;
        if (_elapsed < 0f)
        {
            Apply(_start);
            return;
        }

        if (_duration <= 0f)
        {
            Finish();
            return;
        }

        while (_elapsed >= _duration)
        {
            _elapsed -= _duration;
            _loopsDone++;
            if (_loops >= 0 && _loopsDone >= _loops)
            {
                Finish();
                return;
            }
            Looped?.Invoke();
        }
        Evaluate(_elapsed / _duration);
    }

    public void Evaluate(float normalizedTime)
    {
        float c = _curve.Evaluate(Mathf.Clamp01(normalizedTime));
        Apply(Vector3.LerpUnclamped(_start, _target, c));
    }

    public void EvaluateAt(float seconds)
    {
        float t = seconds - Mathf.Max(0f, _delay);
        if (t < 0f)
        {
            Apply(_start);
            return;
        }
        if (_duration <= 0f || (_loops >= 0 && t >= _duration * _loops))
        {
            Evaluate(1f);
            return;
        }
        Evaluate((t % _duration) / _duration);
    }

    private void Finish()
    {
        _isPlaying = false;
        Evaluate(1f);
        if (Application.isPlaying) enabled = false;
        Completed?.Invoke();
        Action callbacks = _finishCallbacks;
        _finishCallbacks = null;
        callbacks?.Invoke();
    }

    private Vector3 GetValue()
    {
        Transform tr = transform;
        switch (_property)
        {
            case TweenProperty.POSITION: return tr.localPosition;
            case TweenProperty.ROTATION: return tr.localEulerAngles;
            case TweenProperty.ALPHA: return Vector3.one * GetCanvasGroup().alpha;
            default: return tr.localScale;
        }
    }

    private CanvasGroup GetCanvasGroup()
    {
        if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
        return _canvasGroup;
    }

    private void Apply(Vector3 value)
    {
        Transform tr = transform;
        switch (_property)
        {
            case TweenProperty.ALPHA:
                GetCanvasGroup().alpha = value.x;
                break;
            case TweenProperty.POSITION:
                tr.localPosition = value;
                break;
            case TweenProperty.ROTATION:
                tr.localRotation = Quaternion.Euler(value);
                break;
            case TweenProperty.SCALE:
                tr.localScale = value;
                break;
        }
    }
}
