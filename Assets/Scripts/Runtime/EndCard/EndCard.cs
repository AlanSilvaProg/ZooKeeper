using UnityEngine;

public class EndCard : Service, ICallToAction
{
    [SerializeField] private GameObject _canvasRoot;
    [SerializeField] private TweenAnimation _fadeTween;
    [SerializeField] private TweenAnimation[] _contentPopTweens;
    [SerializeField] private TweenAnimation _buttonPopTween;
    [SerializeField] private TweenAnimation[] _buttonLoopTweens;

    public override void DoRegistry() => ServiceLocator.Register<ICallToAction>(this);

    private void OnDestroy() => ServiceLocator.Unregister<ICallToAction>(this);

    public void Show()
    {
        if (_canvasRoot.activeSelf) return;

        _canvasRoot.SetActive(true);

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
        foreach (var tween in _buttonLoopTweens)
        {
            tween.Play();
        }
    }
}
