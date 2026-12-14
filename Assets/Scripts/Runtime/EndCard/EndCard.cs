using UnityEngine;

public class EndCard : Service, ICallToAction
{
    [SerializeField] private GameObject _canvasRoot;
    [SerializeField] private TweenAnimation _fadeTween;
    [SerializeField] private TweenAnimation[] _contentPopTweens;
    [SerializeField] private TweenAnimation _buttonPopTween;
    [SerializeField] private TweenAnimation[] _buttonLoopTweens;
    [SerializeField] private TweenAnimation _shineTween;
    [SerializeField] private int _shineEveryLoops = 1;

    private IAudio _audio;
    private int _shineLoopCount;

    public override void DoRegistry() => ServiceLocator.Register<ICallToAction>(this);

    private void Start() => ServiceLocator.TryGet(out _audio);

    private void OnDestroy()
    {
        ServiceLocator.Unregister<ICallToAction>(this);
        if (_shineTween != null) _shineTween.Looped -= OnShineLooped;
    }

    public bool IsShowing => _canvasRoot != null && _canvasRoot.activeSelf;

    public void Show()
    {
        if (_canvasRoot.activeSelf) return;

        _canvasRoot.SetActive(true);
        _audio?.Play(SoundType.ROAR);

        foreach (var tween in _contentPopTweens)
        {
            tween.SetValue(Vector3.zero);
        }

        _buttonPopTween.SetValue(Vector3.zero);
        _fadeTween.SetValue(Vector3.zero).Play().AddFinishCallBack(PlayContent);
    }

    private void PlayContent()
    {
        foreach (var tween in _contentPopTweens)
        {
            tween.Play();
        }

        _buttonPopTween.Play().AddFinishCallBack(PlayButtonLoops);
    }

    private void PlayButtonLoops()
    {
        _audio?.Play(SoundType.SHINE);

        if (_shineTween != null)
        {
            _shineLoopCount = 0;
            _shineTween.Looped -= OnShineLooped;
            _shineTween.Looped += OnShineLooped;
        }

        foreach (var tween in _buttonLoopTweens)
        {
            tween.Play();
        }
    }

    private void OnShineLooped()
    {
        _shineLoopCount++;
        if (_shineLoopCount % Mathf.Max(1, _shineEveryLoops) == 0) _audio?.Play(SoundType.SHINE);
    }
}
