using UnityEngine;

public abstract class Clickable : MonoBehaviour, IClickable
{
    [SerializeField, HideInInspector] private Renderer _renderer;
    [SerializeField] private Renderer[] _renderers;
    [SerializeField] private float _padding = 0.1f;
    [SerializeField] private int _priority = -1;

    private static readonly Vector3[] _corners = new Vector3[8];

    protected virtual int DefaultPriority => 0;

    public int Priority => _priority >= 0 ? _priority : DefaultPriority;

    public bool IsVisible
    {
        get
        {
            if (_renderers == null) return false;

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null && _renderers[i].isVisible) return true;
            }

            return false;
        }
    }

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if (_renderers != null && _renderers.Length > 0 && _renderer == null) return;

        var list = new System.Collections.Generic.List<Renderer>();
        if (_renderer != null) list.Add(_renderer);

        foreach (var candidate in GetComponentsInChildren<Renderer>(true))
        {
            if (!list.Contains(candidate) && IsOwnedRenderer(candidate)) list.Add(candidate);
        }

        _renderers = list.ToArray();
        _renderer = null;
    }

    private bool IsOwnedRenderer(Renderer candidate)
    {
        if (!(candidate is MeshRenderer) && !(candidate is SkinnedMeshRenderer)) return false;
        if (candidate.GetComponentInParent<Canvas>(true) != null) return false;

        return candidate.GetComponentInParent<Clickable>(true) == this;
    }
#endif

    protected virtual void OnEnable() => ClickableRegistry.Register(this);

    protected virtual void OnDisable() => ClickableRegistry.Unregister(this);

    public bool CheckBounds(Ray ray, out float distance)
    {
        distance = float.MaxValue;

        if (!TryGetBounds(out Bounds bounds)) return false;

        bounds.Expand(_padding * 2f);
        return bounds.IntersectRay(ray, out distance);
    }

    public bool TryGetScreenRect(Camera camera, out Rect rect)
    {
        rect = default;

        if (camera == null || !TryGetBounds(out Bounds bounds)) return false;

        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;

        for (int i = 0; i < 8; i++)
        {
            _corners[i] = new Vector3(
                (i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y,
                (i & 4) == 0 ? min.z : max.z);

            Vector3 screen = camera.WorldToScreenPoint(_corners[i]);
            if (screen.z <= 0f) return false;

            minX = Mathf.Min(minX, screen.x);
            minY = Mathf.Min(minY, screen.y);
            maxX = Mathf.Max(maxX, screen.x);
            maxY = Mathf.Max(maxY, screen.y);
        }

        rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return true;
    }

    private bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;

        if (!IsVisible) return false;

        return TryGetWorldBounds(out bounds);
    }

    public bool TryGetWorldBounds(out Bounds bounds)
    {
        bounds = default;

        if (_renderers == null) return false;

        bool found = false;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer current = _renderers[i];
            if (current == null || !current.enabled || !current.gameObject.activeInHierarchy) continue;

            if (!found)
            {
                bounds = current.bounds;
                found = true;
                continue;
            }

            bounds.Encapsulate(current.bounds);
        }

        return found && bounds.size.sqrMagnitude > 0.0001f;
    }

    public abstract void Click();
}
