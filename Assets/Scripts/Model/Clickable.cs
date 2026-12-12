using UnityEngine;

public abstract class Clickable : MonoBehaviour, IClickable
{
    [SerializeField] private Renderer _renderer;

    private bool _isVisible;

    public bool IsVisible => _isVisible;

    protected virtual void OnValidate()
    {
        if(_renderer == null)
        {
             TryGetComponent<Renderer>(out _renderer);
        }
    }

    /// <summary>
    /// Registers this clickable. Derived classes overriding this must call base.OnEnable().
    /// </summary>
    protected virtual void OnEnable() => ClickableRegistry.Register(this);

    /// <summary>
    /// Unregisters this clickable. Derived classes overriding this must call base.OnDisable().
    /// </summary>
    protected virtual void OnDisable() => ClickableRegistry.Unregister(this);

    // Note: OnBecameVisible/OnBecameInvisible only fire if the Renderer is on the same GameObject as this component.
    private void OnBecameVisible() => _isVisible = true;

    private void OnBecameInvisible() => _isVisible = false;

    public bool CheckBounds(Ray ray, out float distance)
    {
        if (!_isVisible || _renderer == null)
        {
            distance = float.MaxValue;
            return false;
        }

        return _renderer.bounds.IntersectRay(ray, out distance);
    }

    public abstract void Click();
}
