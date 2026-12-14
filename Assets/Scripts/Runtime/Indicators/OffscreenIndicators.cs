using System.Collections.Generic;
using UnityEngine;

public class OffscreenIndicators : Service, IOffscreenIndicators
{
    private class Slot
    {
        public Animal Animal;
        public IndicatorView View;
        public bool Shown;
        public float Side;
        public float Distance;
        public float Y;
    }

    [SerializeField] private Camera _camera;
    [SerializeField] private RectTransform _root;
    [SerializeField] private Transform _station;
    [SerializeField] private IndicatorView _stationView;
    [SerializeField] private IndicatorView _animalTemplate;
    [SerializeField] private GameObject _endCardRoot;

    [Header("Visibility")]
    [SerializeField, Range(0f, 1f)] private float _appearBelow = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _disappearAbove = 0.45f;

    [Header("Layout")]
    [SerializeField] private float _edgeMargin = 12f;
    [SerializeField] private float _topMargin = 260f;
    [SerializeField] private float _bottomMargin = 380f;
    [SerializeField] private float _stackSpacing = 12f;

    private const int MaxPlaced = 16;
    private const int MaxAttempts = 12;

    private static readonly Vector3[] Corners = new Vector3[8];

    private readonly List<Slot> _slots = new List<Slot>();
    private readonly List<Slot> _candidates = new List<Slot>();
    private readonly float[] _placedLeft = new float[MaxPlaced];
    private readonly float[] _placedRight = new float[MaxPlaced];

    private IUnlockedAnimals _unlocked;
    private ICameraFocus _focus;
    private Bounds _stationBounds;
    private bool _hasStation;
    private bool _stationShown;
    private float _stationSide;
    private int _placedLeftCount;
    private int _placedRightCount;

    public override void DoRegistry() => ServiceLocator.Register<IOffscreenIndicators>(this);

    private void OnDestroy() => ServiceLocator.Unregister<IOffscreenIndicators>(this);

    private void Start()
    {
        if (_camera == null) _camera = Camera.main;

        ServiceLocator.TryGet(out _unlocked);
        ServiceLocator.TryGet(out _focus);

        CacheStationBounds();

        _stationView.Clicked += OnStationClicked;
        _animalTemplate.gameObject.SetActive(false);
    }

    private void CacheStationBounds()
    {
        if (_station == null) return;

        CollectableResource[] sources = _station.GetComponentsInChildren<CollectableResource>(true);

        for (int i = 0; i < sources.Length; i++)
        {
            if (!sources[i].TryGetWorldBounds(out Bounds bounds)) continue;

            if (!_hasStation)
            {
                _stationBounds = bounds;
                _hasStation = true;
            }
            else
            {
                _stationBounds.Encapsulate(bounds);
            }
        }
    }

    private void LateUpdate()
    {
        if (_camera == null) return;

        if (_focus == null) ServiceLocator.TryGet(out _focus);
        if (_unlocked == null) ServiceLocator.TryGet(out _unlocked);

        float dt = Time.unscaledDeltaTime;
        bool suppressed = (_endCardRoot != null && _endCardRoot.activeInHierarchy) || (_focus != null && _focus.IsCinematic);

        _placedLeftCount = 0;
        _placedRightCount = 0;

        if (suppressed) HideAll();
        else
        {
            UpdateStation();
            UpdateAnimals();
        }

        TickAll(dt);
    }

    private void HideAll()
    {
        _stationShown = false;
        _stationView.SetShown(false);

        for (int i = 0; i < _slots.Count; i++)
        {
            _slots[i].Shown = false;
            _slots[i].View.SetShown(false);
        }
    }

    private void TickAll(float dt)
    {
        _stationView.Tick(dt);

        for (int i = 0; i < _slots.Count; i++) _slots[i].View.Tick(dt);
    }

    private AnimalNeedBalloon FindNeedBalloon()
    {
        if (_unlocked == null) return null;

        for (int i = _unlocked.Unlocked.Count - 1; i >= 0; i--)
        {
            AnimalNeedBalloon balloon = _unlocked.Unlocked[i].NeedBalloon;
            if (balloon != null && balloon.IsShowing) return balloon;
        }

        return null;
    }

    private void UpdateStation()
    {
        AnimalNeedBalloon balloon = FindNeedBalloon();

        if (balloon == null || !_hasStation || !ProjectBounds(_stationBounds, out float minX, out float maxX, out float centerY))
        {
            _stationShown = false;
            _stationView.SetShown(false);
            return;
        }

        _stationShown = ShouldShow(_stationShown, minX, maxX, out _stationSide);

        if (!_stationShown)
        {
            _stationView.SetShown(false);
            return;
        }

        PlaceView(_stationView, _stationSide, centerY);
        _stationView.SetNeed(balloon.IconSprite, 0f, 0);
        _stationView.SetShown(true);
    }

    private void UpdateAnimals()
    {
        int count = _unlocked != null ? _unlocked.Unlocked.Count : 0;

        while (_slots.Count < count) CreateSlot(_unlocked.Unlocked[_slots.Count]);

        _candidates.Clear();

        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            AnimalNeedBalloon balloon = slot.Animal.NeedBalloon;

            if (balloon == null || !balloon.IsShowing || !slot.Animal.TryGetWorldBounds(out Bounds bounds) ||
                !ProjectBounds(bounds, out float minX, out float maxX, out float centerY))
            {
                slot.Shown = false;
                slot.View.SetShown(false);
                continue;
            }

            slot.Shown = ShouldShow(slot.Shown, minX, maxX, out slot.Side);

            if (!slot.Shown)
            {
                slot.View.SetShown(false);
                continue;
            }

            Vector3 balloonScreen = _camera.WorldToScreenPoint(balloon.transform.position);
            slot.Y = balloonScreen.z > 0f ? balloonScreen.y : centerY;
            slot.Distance = Mathf.Abs((minX + maxX) * 0.5f - _camera.pixelWidth * 0.5f);
            slot.View.SetNeed(balloon.IconSprite, balloon.FillAmount, balloon.Remaining);

            InsertSorted(slot);
        }

        for (int i = 0; i < _candidates.Count; i++)
        {
            Slot slot = _candidates[i];
            PlaceView(slot.View, slot.Side, slot.Y);
            slot.View.SetShown(true);
        }
    }

    private void InsertSorted(Slot slot)
    {
        _candidates.Add(slot);

        int index = _candidates.Count - 1;

        while (index > 0 && _candidates[index - 1].Distance > slot.Distance)
        {
            _candidates[index] = _candidates[index - 1];
            index--;
        }

        _candidates[index] = slot;
    }

    private void CreateSlot(Animal animal)
    {
        IndicatorView view = Instantiate(_animalTemplate, _animalTemplate.transform.parent);
        view.name = "Indicator_" + animal.name;
        view.Owner = animal;
        view.Clicked += OnAnimalClicked;

        _slots.Add(new Slot { Animal = animal, View = view });
    }

    private bool ShouldShow(bool currentlyShown, float minX, float maxX, out float side)
    {
        float width = Mathf.Max(0.0001f, maxX - minX);
        float screenWidth = _camera.pixelWidth;
        float visible = Mathf.Clamp01((Mathf.Min(maxX, screenWidth) - Mathf.Max(minX, 0f)) / width);

        side = (minX + maxX) * 0.5f < screenWidth * 0.5f ? -1f : 1f;

        return currentlyShown ? visible < _disappearAbove : visible < _appearBelow;
    }

    private bool ProjectBounds(Bounds bounds, out float minX, out float maxX, out float centerY)
    {
        minX = float.MaxValue;
        maxX = float.MinValue;
        centerY = 0f;

        Vector3 min = bounds.min;
        Vector3 max = bounds.max;

        for (int i = 0; i < 8; i++)
        {
            Corners[i] = new Vector3(
                (i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y,
                (i & 4) == 0 ? min.z : max.z);

            Vector3 screen = _camera.WorldToScreenPoint(Corners[i]);
            if (screen.z <= 0f) return false;

            minX = Mathf.Min(minX, screen.x);
            maxX = Mathf.Max(maxX, screen.x);
        }

        Vector3 center = _camera.WorldToScreenPoint(bounds.center);
        if (center.z <= 0f) return false;

        centerY = center.y;
        return true;
    }

    private void PlaceView(IndicatorView view, float side, float screenY)
    {
        Rect rect = _root.rect;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, new Vector2(0f, screenY), null, out Vector2 local);

        float halfHeight = view.Height * 0.5f;
        float minY = rect.yMin + _bottomMargin + halfHeight;
        float maxY = rect.yMax - _topMargin - halfHeight;
        float spacing = view.Height + _stackSpacing;

        float[] placed = side < 0f ? _placedLeft : _placedRight;
        int placedCount = side < 0f ? _placedLeftCount : _placedRightCount;

        float y = Mathf.Clamp(local.y, minY, Mathf.Max(minY, maxY));
        float best = y;

        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            int step = (attempt + 1) / 2;
            float candidate = y + (attempt % 2 == 1 ? 1f : -1f) * step * spacing;

            if (candidate < minY || candidate > maxY) continue;

            if (IsFree(placed, placedCount, candidate, spacing))
            {
                best = candidate;
                break;
            }
        }

        if (placedCount < MaxPlaced)
        {
            placed[placedCount] = best;
            if (side < 0f) _placedLeftCount++;
            else _placedRightCount++;
        }

        float x = side * (rect.width * 0.5f - _edgeMargin - view.OuterHalfWidth);
        view.Place(new Vector2(x, best), side);
    }

    private static bool IsFree(float[] placed, int count, float y, float spacing)
    {
        for (int i = 0; i < count; i++)
        {
            if (Mathf.Abs(placed[i] - y) < spacing - 0.01f) return false;
        }

        return true;
    }

    private void OnStationClicked(IndicatorView view)
    {
        if (_focus != null && _hasStation) _focus.FocusOn(_stationBounds.center);
    }

    private void OnAnimalClicked(IndicatorView view)
    {
        if (_focus == null || view.Owner == null) return;

        if (view.Owner.TryGetWorldBounds(out Bounds bounds)) _focus.FocusOn(bounds.center);
    }

    public bool TryGetStationIndicator(out Rect screenRect, out float side)
    {
        screenRect = default;
        side = _stationSide;

        if (!_stationView.IsShown) return false;

        screenRect = _stationView.GetScreenRect();
        return true;
    }

    public bool TryGetAnimalIndicator(Animal animal, out Rect screenRect, out float side)
    {
        screenRect = default;
        side = 0f;

        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            if (slot.Animal != animal || !slot.View.IsShown) continue;

            screenRect = slot.View.GetScreenRect();
            side = slot.Side;
            return true;
        }

        return false;
    }
}
