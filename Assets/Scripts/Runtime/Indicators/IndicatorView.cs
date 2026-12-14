using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class IndicatorView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private RectTransform _rect;
    [SerializeField] private RectTransform _visual;
    [SerializeField] private RectTransform _pointer;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private Image _icon;
    [SerializeField] private Image _fill;
    [SerializeField] private TextMeshProUGUI _remainingText;
    [SerializeField] private float _popDuration = 0.2f;
    [SerializeField] private float _pulseAmount = 0.05f;
    [SerializeField] private float _pulseSpeed = 4f;
    [SerializeField] private float _bobDistance = 10f;
    [SerializeField] private float _pointerGap = 6f;
    [SerializeField] private bool _pointerOnly;

    private static readonly Vector3[] Corners = new Vector3[4];

    private Vector3 _baseScale;
    private bool _initialized;
    private bool _shown;
    private float _pop;
    private float _side = 1f;
    private int _lastRemaining = -1;

    public event Action<IndicatorView> Clicked;

    public Animal Owner { get; set; }
    public bool IsShown => _shown;
    public float Width => _rect.rect.width;
    public float Height => _rect.rect.height;
    public float OuterHalfWidth => _pointerOnly ? Width * 0.5f + _bobDistance : Width * 0.5f + _pointer.rect.width + _pointerGap + _bobDistance;

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (_initialized) return;

        _initialized = true;

        if (_visual != null)
        {
            _baseScale = _visual.localScale;
            _visual.localScale = Vector3.zero;
        }

        _pointer.localScale = Vector3.zero;
    }

    public void SetShown(bool shown)
    {
        if (_shown == shown) return;

        Initialize();
        _shown = shown;

        if (shown && !gameObject.activeSelf)
        {
            _pop = 0f;
            gameObject.SetActive(true);
        }

        _group.blocksRaycasts = shown;
    }

    public void Place(Vector2 anchoredPosition, float side)
    {
        _rect.anchoredPosition = anchoredPosition;
        _side = side;
        _pointer.localRotation = Quaternion.Euler(0f, 0f, side > 0f ? 90f : -90f);
    }

    public void SetNeed(Sprite icon, float fill, int remaining)
    {
        if (_icon != null && _icon.sprite != icon) _icon.sprite = icon;
        if (_fill != null) _fill.fillAmount = fill;

        if (_remainingText != null && remaining != _lastRemaining)
        {
            _lastRemaining = remaining;
            _remainingText.SetText("{0}", remaining);
        }
    }

    public Rect GetScreenRect()
    {
        _rect.GetWorldCorners(Corners);
        return Rect.MinMaxRect(Corners[0].x, Corners[0].y, Corners[2].x, Corners[2].y);
    }

    public void Tick(float deltaTime)
    {
        if (!gameObject.activeSelf) return;

        Initialize();
        _pop = Mathf.MoveTowards(_pop, _shown ? 1f : 0f, deltaTime / Mathf.Max(0.01f, _popDuration));

        if (!_shown && _pop <= 0f)
        {
            if (_visual != null) _visual.localScale = Vector3.zero;
            _pointer.localScale = Vector3.zero;
            gameObject.SetActive(false);
            return;
        }

        float wave = Mathf.Sin(Time.unscaledTime * _pulseSpeed);
        float eased = _shown ? EaseOutBack(_pop) : _pop;
        float pulse = 1f + wave * _pulseAmount * _pop;

        _group.alpha = Mathf.Clamp01(_pop * 2f);
        if (_visual != null) _visual.localScale = _baseScale * (eased * pulse);

        if (_pointerOnly)
        {
            _pointer.localScale = Vector3.one * (eased * pulse);
            _pointer.anchoredPosition = new Vector2(_side * (wave * 0.5f + 0.5f) * _bobDistance, 0f);
            return;
        }

        _pointer.localScale = Vector3.one * eased;

        float offset = Width * 0.5f + _pointer.rect.width * 0.5f + _pointerGap + (wave * 0.5f + 0.5f) * _bobDistance;
        _pointer.anchoredPosition = new Vector2(_side * offset, 0f);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_shown) Clicked?.Invoke(this);
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}
