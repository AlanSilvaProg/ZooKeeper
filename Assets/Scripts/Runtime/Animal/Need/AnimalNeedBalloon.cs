using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AnimalNeedBalloon : MonoBehaviour
{
    [Serializable]
    private struct NeedIcon
    {
        public CollectableType Type;
        public Sprite Sprite;
    }

    [SerializeField] private GameObject _content;
    [SerializeField] private Image _icon;
    [SerializeField] private Image _fill;
    [SerializeField] private TextMeshProUGUI _remainingText;
    [SerializeField] private NeedIcon[] _icons;
    [SerializeField] private TweenAnimation _showTween;
    [SerializeField] private TweenAnimation _hideTween;

    private FeedingContainer _current;
    private FeedingContainer _pending;
    private bool _hiding;
    private Action _hiddenCallback;

    public FeedingContainer Current => _current;
    public bool IsShowing => _current != null && _content.activeSelf;
    public Sprite IconSprite => _icon.sprite;
    public float FillAmount => _fill.fillAmount;
    public int Remaining => _current != null ? Mathf.Max(0, _current.Capacity - _current.StoredAmount) : 0;

    private void Awake()
    {
        if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;

        _content.SetActive(false);
    }

    private void OnDestroy() => Unbind();

    public void Display(FeedingContainer container)
    {
        if (container == null)
        {
            Hide();
            return;
        }

        _pending = container;

        if (_hiding) return;

        if (_current == null)
        {
            ShowPending();
            return;
        }

        BeginHide();
    }

    public void Hide(Action hiddenCallback = null)
    {
        _pending = null;

        if (_current == null && !_hiding)
        {
            hiddenCallback?.Invoke();
            return;
        }

        _hiddenCallback += hiddenCallback;

        if (!_hiding) BeginHide();
    }

    private void ShowPending()
    {
        _current = _pending;
        _pending = null;

        _current.StoredAmountChanged += UpdateProgress;

        _icon.sprite = GetIcon(_current.ResourceType);
        UpdateProgress();

        _content.SetActive(true);
        _showTween.SetValue(Vector3.zero).Play();
    }

    private void BeginHide()
    {
        _hiding = true;
        _showTween.Stop();
        _hideTween.Play().AddFinishCallBack(HideFinished);
    }

    private void HideFinished()
    {
        Unbind();
        _hiding = false;
        _content.SetActive(false);

        if (_pending != null) ShowPending();

        Action callback = _hiddenCallback;
        _hiddenCallback = null;
        callback?.Invoke();
    }

    private void Unbind()
    {
        if (_current == null) return;

        _current.StoredAmountChanged -= UpdateProgress;
        _current = null;
    }

    private void UpdateProgress()
    {
        if (_current == null) return;

        _fill.fillAmount = _current.Capacity > 0 ? Mathf.Clamp01((float)_current.StoredAmount / _current.Capacity) : 0f;

        if (_remainingText != null) _remainingText.SetText((Mathf.Max(0, _current.Capacity - _current.StoredAmount)).ToString());
    }

    private Sprite GetIcon(CollectableType type)
    {
        for (int i = 0; i < _icons.Length; i++)
        {
            if (_icons[i].Type == type) return _icons[i].Sprite;
        }

        return null;
    }
}
