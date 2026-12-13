using UnityEngine;

public abstract class Clickable : MonoBehaviour, IClickable
{
    [SerializeField] private Renderer _renderer;

    public bool IsVisible => _renderer != null && _renderer.isVisible;

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if(_renderer == null)
        {
             TryGetComponent<Renderer>(out _renderer);
        }
    }
#endif

    protected virtual void OnEnable() => ClickableRegistry.Register(this);

    protected virtual void OnDisable() => ClickableRegistry.Unregister(this);

    public bool CheckBounds(Ray ray, out float distance)
    {
        if (!IsVisible)
        {
            distance = float.MaxValue;
            return false;
        }

        return _renderer.bounds.IntersectRay(ray, out distance);
    }

    public abstract void Click();
}