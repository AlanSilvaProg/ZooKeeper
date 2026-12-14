using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class ClickInput : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField, Range(0f, 0.1f)] private float _dragThreshold = 0.04f; // fraction of Screen.width
    [SerializeField, Range(0f, 0.1f)] private float _screenTolerance = 0.03f; // fraction of min(width, height)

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

        IClickable target = Pick(Input.mousePosition);

        target?.Click();
    }

    internal IClickable Pick(Vector2 screenPoint)
    {
        IClickable hit = PickByRay(_camera.ScreenPointToRay(screenPoint));
        return hit ?? PickByScreenRect(screenPoint);
    }

    private IClickable PickByRay(Ray ray)
    {
        IReadOnlyList<IClickable> all = ClickableRegistry.All;
        IClickable best = null;
        float bestDistance = float.MaxValue;
        int bestPriority = int.MinValue;

        for (int i = 0; i < all.Count; i++)
        {
            IClickable clickable = all[i];

            if (!clickable.CheckBounds(ray, out float d)) continue;

            int priority = clickable.Priority;
            if (priority < bestPriority || (priority == bestPriority && d >= bestDistance)) continue;

            bestPriority = priority;
            bestDistance = d;
            best = clickable;
        }

        return best;
    }

    private IClickable PickByScreenRect(Vector2 screenPoint)
    {
        IReadOnlyList<IClickable> all = ClickableRegistry.All;
        float tolerance = _screenTolerance * Mathf.Min(_camera.pixelWidth, _camera.pixelHeight);
        IClickable best = null;
        float bestDistance = float.MaxValue;
        int bestPriority = int.MinValue;

        for (int i = 0; i < all.Count; i++)
        {
            IClickable clickable = all[i];
            if (!clickable.TryGetScreenRect(_camera, out Rect rect)) continue;

            rect.xMin -= tolerance;
            rect.yMin -= tolerance;
            rect.xMax += tolerance;
            rect.yMax += tolerance;

            if (!rect.Contains(screenPoint)) continue;

            float d = Vector2.Distance(rect.center, screenPoint);
            int priority = clickable.Priority;
            if (priority < bestPriority || (priority == bestPriority && d >= bestDistance)) continue;

            bestPriority = priority;
            bestDistance = d;
            best = clickable;
        }

        return best;
    }
}
