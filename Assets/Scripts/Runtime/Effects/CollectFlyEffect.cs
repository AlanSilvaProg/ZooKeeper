using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CollectFlyEffect : Service, ICollectFlyEffect
{
    [Serializable]
    private struct FlyTarget
    {
        public CollectableType Type;
        public Sprite Sprite;
        public RectTransform Target;
        public TweenAnimation Pulse;
    }

    private class Flyer
    {
        public RectTransform Rect;
        public Image Image;
        public CollectableType Type;
        public int Amount;
        public int TargetIndex;
        public Vector2 Origin;
        public Vector2 Burst;
        public Vector2 Control;
        public Vector2 End;
        public float Elapsed;
        public bool Started;
    }

    [SerializeField] private RectTransform _container;
    [SerializeField] private Material _material;
    [SerializeField] private FlyTarget[] _targets;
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
        _camera = Camera.main;
    }

    private void OnDestroy() => ServiceLocator.Unregister<ICollectFlyEffect>(this);

    public void Play(Vector3 worldPosition, CollectableType type, int amount)
    {
        if (amount <= 0) return;

        if (_inventory == null) ServiceLocator.TryGet(out _inventory);
        if (_camera == null) _camera = Camera.main;

        int targetIndex = FindTarget(type);

        if (targetIndex < 0 || _camera == null || _container == null)
        {
            _inventory?.Collect(type, amount);
            return;
        }

        Vector3 screen = _camera.WorldToScreenPoint(worldPosition);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_container, screen, null, out Vector2 origin);

        FlyTarget target = _targets[targetIndex];
        Vector2 end = _container.InverseTransformPoint(target.Target.position);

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
            flyer.TargetIndex = targetIndex;
            flyer.Origin = origin;
            flyer.Burst = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            flyer.End = end;
            flyer.Control = (flyer.Burst + end) * 0.5f + Vector2.up * _arcHeight * UnityEngine.Random.Range(0.6f, 1.2f);
            flyer.Elapsed = -_stagger * i;
            flyer.Started = false;
            flyer.Image.sprite = target.Sprite;
            flyer.Rect.anchoredPosition = origin;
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
            flyer.Rect.anchoredPosition = Vector2.LerpUnclamped(flyer.Origin, flyer.Burst, eased);
            flyer.Rect.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, eased);
            return true;
        }

        t -= _burstDuration;

        if (t < _holdDuration)
        {
            flyer.Rect.anchoredPosition = flyer.Burst;
            flyer.Rect.localScale = Vector3.one;
            return true;
        }

        t -= _holdDuration;

        float f = _flyDuration > 0f ? t / _flyDuration : 1f;
        if (f >= 1f) return false;

        float e = f * f;
        float inv = 1f - e;
        flyer.Rect.anchoredPosition = inv * inv * flyer.Burst + 2f * inv * e * flyer.Control + e * e * flyer.End;
        flyer.Rect.localScale = Vector3.one * Mathf.Lerp(1f, _endScale, e);
        return true;
    }

    private void Arrive(Flyer flyer)
    {
        _inventory?.Collect(flyer.Type, flyer.Amount);

        TweenAnimation pulse = _targets[flyer.TargetIndex].Pulse;
        if (pulse != null) pulse.Play();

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
        flyer.Rect.sizeDelta = _flyerSize;

        flyer.Image = go.GetComponent<Image>();
        flyer.Image.raycastTarget = false;
        flyer.Image.preserveAspect = true;
        if (_material != null) flyer.Image.material = _material;

        return flyer;
    }

    private int FindTarget(CollectableType type)
    {
        for (int i = 0; i < _targets.Length; i++)
        {
            if (_targets[i].Type == type && _targets[i].Target != null) return i;
        }

        return -1;
    }
}
