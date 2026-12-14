using UnityEngine;

public class Tutorial : MonoBehaviour
{
    private enum Phase
    {
        DRAG,
        GUIDE,
        PET,
        DONE
    }

    [SerializeField] private Animal _animal;
    [SerializeField] private CollectableResource[] _sources;
    [SerializeField] private Camera _camera;
    [SerializeField] private Canvas _canvas;
    [SerializeField] private GameObject _canvasRoot;

    [Header("Drag hint")]
    [SerializeField] private CanvasGroup _dragGroup;
    [SerializeField] private RectTransform _hand;
    [SerializeField] private CanvasGroup _handGroup;
    [SerializeField] private RectTransform _dragRing;
    [SerializeField] private CanvasGroup _dragRingGroup;
    [SerializeField, Range(0f, 1f)] private float _dragFromX = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _dragToX = 0.75f;
    [SerializeField, Range(0f, 1f)] private float _dragY = 0.55f;
    [SerializeField, Range(0.1f, 1f)] private float _dragMaxLength = 0.6f;
    [SerializeField] private float _dragCycle = 2.8f;

    [Header("Arrow")]
    [SerializeField] private CanvasGroup _arrowGroup;
    [SerializeField] private RectTransform _arrow;
    [SerializeField] private RectTransform _targetRing;
    [SerializeField] private CanvasGroup _targetRingGroup;
    [SerializeField] private float _arrowOffset = 24f;
    [SerializeField] private float _bobAmplitude = 18f;
    [SerializeField] private float _bobSpeed = 4f;
    [SerializeField] private float _indicatorGap = 10f;
    [SerializeField, Range(0f, 0.3f)] private float _edgeMargin = 0.08f;
    [SerializeField] private float _fadeDuration = 0.2f;

    private const float PressTime = 0.3f;
    private const float SlideStart = 0.45f;
    private const float SlideEnd = 1.45f;
    private const float ReleaseFade = 0.3f;
    private const float HandFade = 0.25f;

    private IInventory _inventory;
    private IOffscreenIndicators _indicators;
    private Phase _phase = Phase.DRAG;
    private float _phaseTime;
    private float _guideFade;
    private float _popTime = 1f;
    private float _ringTime;
    private Object _lastTarget;
    private bool _finishing;
    private float _finishFade = 1f;

    private void Start()
    {
        if (_camera == null) _camera = Camera.main;
        ServiceLocator.TryGet(out _inventory);
        ServiceLocator.TryGet(out _indicators);

        if (_animal != null)
        {
            _animal.TreatFinished += OnTreatFinished;
            _animal.Petted += OnPetted;
        }

        _arrowGroup.alpha = 0f;
        _targetRingGroup.alpha = 0f;
        _dragGroup.alpha = 1f;
        _handGroup.alpha = 0f;
        _dragRingGroup.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (_animal == null) return;

        _animal.TreatFinished -= OnTreatFinished;
        _animal.Petted -= OnPetted;
    }

    private void OnTreatFinished()
    {
        if (_phase == Phase.DONE || _phase == Phase.PET) return;

        _phase = Phase.PET;
        _lastTarget = null;
    }

    private void OnPetted()
    {
        if (_phase != Phase.PET) return;

        _phase = Phase.DONE;
        _finishing = true;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (_finishing)
        {
            UpdateFinish(dt);
            return;
        }

        if (_phase == Phase.DRAG)
        {
            if (Input.GetMouseButtonDown(0) || Input.touchCount > 0)
            {
                _phase = Phase.GUIDE;
                _phaseTime = 0f;
            }
            else
            {
                _phaseTime += dt;
                AnimateDrag(_phaseTime % _dragCycle);
                return;
            }
        }

        if (_phase == Phase.GUIDE || _phase == Phase.PET)
        {
            _phaseTime += dt;
            _dragGroup.alpha = Mathf.MoveTowards(_dragGroup.alpha, 0f, dt / (_fadeDuration * 0.5f));
            _guideFade = Mathf.MoveTowards(_guideFade, 1f, dt / _fadeDuration);
            UpdateGuide(dt);
        }
    }

    private void UpdateFinish(float dt)
    {
        _finishFade = Mathf.MoveTowards(_finishFade, 0f, dt / _fadeDuration);

        _dragGroup.alpha *= _finishFade;
        _arrowGroup.alpha *= _finishFade;
        _targetRingGroup.alpha *= _finishFade;

        if (_finishFade > 0f) return;

        _canvasRoot.SetActive(false);
        enabled = false;
    }

    private void AnimateDrag(float t)
    {
        float scale = ScaleFactor();
        float width = Screen.width;
        float height = Screen.height;
        float center = width * (_dragFromX + _dragToX) * 0.5f;
        float half = Mathf.Min(width * (_dragToX - _dragFromX), height * _dragMaxLength) * 0.5f;
        float from = center - half;
        float to = center + half;
        float y = height * _dragY;

        float slide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SlideStart, SlideEnd, t));
        float x = Mathf.Lerp(from, to, slide);
        Vector2 position = new Vector2(x, y) / scale;

        _hand.anchoredPosition = position;
        _dragRing.anchoredPosition = position;

        float handAlpha = Mathf.Clamp01(t / HandFade) * (1f - Mathf.Clamp01((t - (SlideEnd + ReleaseFade)) / HandFade));
        _handGroup.alpha = handAlpha;

        float pressed = Mathf.Clamp01((t - HandFade) / PressTime);
        float press = Mathf.Sin(pressed * Mathf.PI * 0.5f);
        float released = Mathf.Clamp01((t - SlideEnd) / ReleaseFade);

        _hand.localScale = Vector3.one * Mathf.Lerp(1f, 0.9f, press * (1f - released));

        float ringScale = Mathf.Lerp(0.5f, 1.1f, press);
        if (released > 0f) ringScale = Mathf.Lerp(1.1f, 1.5f, released);
        _dragRing.localScale = Vector3.one * ringScale;

        float ringAlpha = t < HandFade ? 0f : Mathf.Lerp(0f, 0.9f, press) * (1f - released);
        _dragRingGroup.alpha = ringAlpha;
    }

    private void UpdateGuide(float dt)
    {
        Object target = _phase == Phase.PET ? ResolvePetTarget(out Clickable clickable) : ResolveTarget(out clickable);

        if (clickable == null || !TryGetPoints(clickable, out Vector2 top, out Vector2 center))
        {
            _arrowGroup.alpha = 0f;
            _targetRingGroup.alpha = 0f;
            return;
        }

        if (target != _lastTarget)
        {
            _lastTarget = target;
            _popTime = 0f;
        }

        _popTime += dt;
        _ringTime += dt;

        float scale = ScaleFactor();
        float w = Screen.width;
        float h = Screen.height;
        float margin = Mathf.Min(w, h) * _edgeMargin;
        float marginX = margin;
        float marginY = margin;

        Vector2 anchor = top + Vector2.up * _arrowOffset * scale;
        bool onScreen = anchor.x >= marginX && anchor.x <= w - marginX && anchor.y >= marginY && anchor.y <= h - marginY;
        float bob = Mathf.Sin(Time.unscaledTime * _bobSpeed) * _bobAmplitude * scale;

        Vector2 position;
        float angle = 0f;

        bool atIndicator = false;
        Rect indicatorRect = default;
        float indicatorSide = 0f;

        if (!onScreen)
        {
            if (_indicators == null) ServiceLocator.TryGet(out _indicators);
            atIndicator = _indicators != null && TryGetIndicator(target, out indicatorRect, out indicatorSide);
        }

        if (onScreen)
        {
            position = anchor + Vector2.up * bob;
        }
        else if (atIndicator)
        {
            float gap = _arrow.rect.width * 0.5f * scale + _indicatorGap * scale;
            float edge = indicatorSide > 0f ? indicatorRect.xMin - gap : indicatorRect.xMax + gap;
            angle = indicatorSide > 0f ? 90f : -90f;
            position = new Vector2(edge - indicatorSide * bob, indicatorRect.center.y);
        }
        else
        {
            Vector2 clamped = new Vector2(Mathf.Clamp(anchor.x, marginX, w - marginX), Mathf.Clamp(anchor.y, marginY, h - marginY));
            Vector2 direction = (anchor - clamped).normalized;
            angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f;
            position = clamped + direction * bob;
        }

        float pop = Mathf.Clamp01(_popTime / 0.25f);
        float popScale = 1f + 0.35f * Mathf.Sin(pop * Mathf.PI) * (1f - pop);

        _arrow.anchoredPosition = position / scale;
        _arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
        _arrow.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, pop) * popScale;
        _arrowGroup.alpha = _guideFade * pop;

        float ringPhase = (_ringTime % 1.4f) / 1.4f;

        if (onScreen)
        {
            _targetRing.anchoredPosition = center / scale;
            _targetRing.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.5f, ringPhase);
            _targetRingGroup.alpha = _guideFade * 0.35f * (1f - ringPhase);
        }
        else
        {
            _targetRingGroup.alpha = 0f;
        }
    }

    private bool TryGetIndicator(Object target, out Rect rect, out float side)
    {
        rect = default;
        side = 0f;

        if (target is CollectableResource) return _indicators.TryGetStationIndicator(out rect, out side);
        if (target is FeedingContainer) return _indicators.TryGetAnimalIndicator(_animal, out rect, out side);

        return false;
    }

    private Object ResolvePetTarget(out Clickable clickable)
    {
        clickable = _animal;
        return _animal;
    }

    private Object ResolveTarget(out Clickable clickable)
    {
        clickable = null;

        FeedingContainer need = GetNeed();
        if (need == null) return null;

        if (_inventory == null) ServiceLocator.TryGet(out _inventory);

        if (_inventory != null)
        {
            CollectableType type = need.ResourceType;
            int missing = need.Capacity - need.StoredAmount;

            if (_inventory.GetAmount(type) < missing && !_inventory.IsFull(type))
            {
                CollectableResource source = GetSource(type);

                if (source != null)
                {
                    clickable = source;
                    return source;
                }
            }
        }

        clickable = need;
        return need;
    }

    private FeedingContainer GetNeed()
    {
        if (_animal == null) return null;

        FeedingContainer current = _animal.NeedBalloon != null ? _animal.NeedBalloon.Current : null;
        if (current != null && current.State != ContainerState.FULL) return current;

        FeedingContainer[] containers = _animal.FeedingContainers;

        for (int i = 0; i < containers.Length; i++)
        {
            if (containers[i] != null && containers[i].State != ContainerState.FULL) return containers[i];
        }

        return null;
    }

    private CollectableResource GetSource(CollectableType type)
    {
        Vector2 screenCenter = new Vector2(Screen.width, Screen.height) * 0.5f;
        CollectableResource best = null;
        bool bestVisible = false;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < _sources.Length; i++)
        {
            CollectableResource source = _sources[i];
            if (source == null || source.Type != type || !source.isActiveAndEnabled) continue;
            if (!source.TryGetWorldBounds(out Bounds bounds)) continue;

            bool visible = source.IsVisible;
            Vector3 screen = _camera.WorldToScreenPoint(bounds.center);
            float distance = screen.z > 0f ? Vector2.Distance(screen, screenCenter) : float.MaxValue * 0.5f;

            if (visible != bestVisible)
            {
                if (!visible) continue;
            }
            else if (distance >= bestDistance)
            {
                continue;
            }

            best = source;
            bestVisible = visible;
            bestDistance = distance;
        }

        return best;
    }

    private bool TryGetPoints(Clickable clickable, out Vector2 top, out Vector2 center)
    {
        top = default;
        center = default;

        if (!clickable.TryGetWorldBounds(out Bounds bounds)) return false;

        Vector3 topWorld = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        Vector3 t = _camera.WorldToScreenPoint(topWorld);
        Vector3 c = _camera.WorldToScreenPoint(bounds.center);

        if (t.z <= 0f || c.z <= 0f) return false;

        top = t;
        center = c;
        return true;
    }

    private float ScaleFactor() => _canvas != null ? Mathf.Max(0.0001f, _canvas.scaleFactor) : 1f;
}
