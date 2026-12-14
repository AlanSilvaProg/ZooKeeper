using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CollectFlyEffect : Service, ICollectFlyEffect
{
    private class Flyer
    {
        public RectTransform Rect;
        public Image Image;
        public CollectableType Type;
        public int Amount;
        public InventoryItemDisplay Display;
        public Vector2 Origin;
        public Vector2 Burst;
        public float Arc;
        public float Elapsed;
        public bool Started;
    }

    [SerializeField] private RectTransform _container;
    [SerializeField] private Material _material;
    [SerializeField] private InventoryItemDisplay[] _displays;
    [SerializeField] private int _maxFlyers = 10;
    [SerializeField] private Vector2 _flyerSize = new Vector2(72f, 72f);
    [SerializeField] private float _burstRadius = 180f;
    [SerializeField] private float _burstDuration = 0.25f;
    [SerializeField] private float _holdDuration = 0.1f;
    [SerializeField] private float _flyDuration = 0.6f;
    [SerializeField] private float _stagger = 0.04f;
    [SerializeField] private float _arcHeight = 160f;
    [SerializeField] private float _endScale = 0.6f;

    private readonly List<Flyer> _active = new List<Flyer>();
    private readonly Stack<Flyer> _pool = new Stack<Flyer>();

    private IInventory _inventory;
    private IAudio _audio;
    private Camera _camera;

    public override void DoRegistry() => ServiceLocator.Register<ICollectFlyEffect>(this);

    protected override void Awake()
    {
        base.Awake();
        enabled = false;
    }

    private void Start()
    {
        ServiceLocator.TryGet(out _inventory);
        ServiceLocator.TryGet(out _audio);
        _camera = Camera.main;
    }

    private void OnDestroy() => ServiceLocator.Unregister<ICollectFlyEffect>(this);

    public void Play(Vector3 worldPosition, CollectableType type, int amount)
    {
        if (amount <= 0) return;

        if (_inventory == null) ServiceLocator.TryGet(out _inventory);
        if (_camera == null) _camera = Camera.main;

        InventoryItemDisplay display = FindDisplay(type);

        if (display == null || _camera == null || _container == null)
        {
            Debug.LogError("CollectFlyEffect: no display, camera or container for " + type + ", collecting instantly.");
            _inventory?.Collect(type, amount);
            return;
        }

        Vector3 screen = _camera.WorldToScreenPoint(worldPosition);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_container, screen, GetUiCamera(), out Vector2 origin);

        int count = Mathf.Min(amount, Mathf.Max(1, _maxFlyers));
        int share = amount / count;
        int rest = amount % count;
        float angleStep = 360f / count;
        float angleStart = UnityEngine.Random.value * 360f;

        for (int i = 0; i < count; i++)
        {
            Flyer flyer = Rent();
            float angle = (angleStart + angleStep * i + UnityEngine.Random.Range(-angleStep, angleStep) * 0.3f) * Mathf.Deg2Rad;
            float radius = _burstRadius * UnityEngine.Random.Range(0.6f, 1f);

            flyer.Type = type;
            flyer.Amount = share + (i < rest ? 1 : 0);
            flyer.Display = display;
            flyer.Origin = origin;
            flyer.Burst = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            flyer.Arc = _arcHeight * UnityEngine.Random.Range(0.6f, 1.2f);
            flyer.Elapsed = -_stagger * i;
            flyer.Started = false;
            flyer.Image.sprite = display.Sprite;
            SetPosition(flyer, origin);
            flyer.Rect.localScale = Vector3.zero;

            _active.Add(flyer);
        }

        enabled = true;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        for (int i = _active.Count - 1; i >= 0; i--)
        {
            Flyer flyer = _active[i];
            flyer.Elapsed += deltaTime;

            if (flyer.Elapsed < 0f) continue;

            if (!flyer.Started)
            {
                flyer.Started = true;
                flyer.Rect.gameObject.SetActive(true);
            }

            if (!Step(flyer))
            {
                Arrive(flyer);
                _active[i] = _active[_active.Count - 1];
                _active.RemoveAt(_active.Count - 1);
            }
        }

        if (_active.Count == 0) enabled = false;
    }

    private bool Step(Flyer flyer)
    {
        float t = flyer.Elapsed;

        if (t < _burstDuration)
        {
            float u = _burstDuration > 0f ? t / _burstDuration : 1f;
            float eased = 1f - (1f - u) * (1f - u);
            SetPosition(flyer, Vector2.LerpUnclamped(flyer.Origin, flyer.Burst, eased));
            flyer.Rect.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, eased);
            return true;
        }

        t -= _burstDuration;

        if (t < _holdDuration)
        {
            SetPosition(flyer, flyer.Burst);
            flyer.Rect.localScale = Vector3.one;
            return true;
        }

        t -= _holdDuration;

        float f = _flyDuration > 0f ? t / _flyDuration : 1f;
        if (f >= 1f) return false;

        float e = f * f;
        float inv = 1f - e;
        Vector2 end = GetEnd(flyer.Display);
        Vector2 control = (flyer.Burst + end) * 0.5f + Vector2.up * flyer.Arc;
        SetPosition(flyer, inv * inv * flyer.Burst + 2f * inv * e * control + e * e * end);
        flyer.Rect.localScale = Vector3.one * Mathf.Lerp(1f, _endScale, e);
        return true;
    }

    private static void SetPosition(Flyer flyer, Vector2 position) => flyer.Rect.localPosition = new Vector3(position.x, position.y, 0f);

    private Vector2 GetEnd(InventoryItemDisplay display)
    {
        RectTransform target = display.Target;
        return _container.InverseTransformPoint(target.TransformPoint(target.rect.center));
    }

    private Camera GetUiCamera()
    {
        Canvas canvas = _container.GetComponentInParent<Canvas>();
        if (canvas == null) return null;

        canvas = canvas.rootCanvas;
        return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private void Arrive(Flyer flyer)
    {
        _inventory?.Collect(flyer.Type, flyer.Amount);

        flyer.Display.Hit();
        if (flyer.Type == CollectableType.STAR) _audio?.Play(SoundType.STAR);

        flyer.Rect.gameObject.SetActive(false);
        _pool.Push(flyer);
    }

    private Flyer Rent()
    {
        if (_pool.Count > 0) return _pool.Pop();

        var go = new GameObject("Flyer", typeof(RectTransform), typeof(Image));
        go.SetActive(false);

        var flyer = new Flyer();
        flyer.Rect = go.GetComponent<RectTransform>();
        flyer.Rect.SetParent(_container, false);
        flyer.Rect.anchorMin = flyer.Rect.anchorMax = flyer.Rect.pivot = new Vector2(0.5f, 0.5f);
        flyer.Rect.sizeDelta = _flyerSize;

        flyer.Image = go.GetComponent<Image>();
        flyer.Image.raycastTarget = false;
        flyer.Image.preserveAspect = true;
        if (_material != null) flyer.Image.material = _material;

        return flyer;
    }

    private InventoryItemDisplay FindDisplay(CollectableType type)
    {
        if (_displays == null) return null;

        for (int i = 0; i < _displays.Length; i++)
        {
            InventoryItemDisplay display = _displays[i];
            if (display != null && display.Type == type && display.Target != null) return display;
        }

        return null;
    }
}
