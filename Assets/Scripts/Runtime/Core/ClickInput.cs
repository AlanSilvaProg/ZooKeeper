using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class ClickInput : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField, Range(0f, 0.1f)] private float _dragThreshold = 0.02f; // fraction of Screen.width

    private Vector2 _pressPosition;

    private void Awake()
    {
        if (_camera == null) _camera = Camera.main;
    }

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            _pressPosition = Input.mousePosition;
            return;
        }

        if (!Input.GetMouseButtonUp(0)) return;

        float distance = Vector2.Distance(_pressPosition, Input.mousePosition);
        if (distance > _dragThreshold * Screen.width) return;

        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject(Input.touchCount > 0 ? Input.GetTouch(0).fingerId : -1))
            return;

        if (_camera == null) return;

        IClickable target = Pick(_camera.ScreenPointToRay(Input.mousePosition));

        target?.Click();
    }

    private IClickable Pick(Ray ray)
    {
        IReadOnlyList<IClickable> all = ClickableRegistry.All;
        IClickable best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < all.Count; i++)
        {
            IClickable clickable = all[i];
            if (!clickable.IsVisible) continue;

            if (clickable.CheckBounds(ray, out float d) && d < bestDistance)
            {
                bestDistance = d;
                best = clickable;
            }
        }

        return best;
    }
}
