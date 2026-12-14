using System;
using UnityEngine;
using UnityEngine.EventSystems;

public class CameraMovement : Service, ICameraFocus
{
    [SerializeField] private Transform leftLimit;
    [SerializeField] private Transform rightLimit;
    [SerializeField] private float speed = 10f;
    [SerializeField] private float _focusDuration = 0.45f;

    [Header("Cinematic")]
    [SerializeField] private float _cinematicMinZoom = 25f;
    [SerializeField, Range(0.3f, 1f)] private float _cinematicMaxZoomRatio = 0.8f;
    [SerializeField, Range(0f, 0.5f)] private float _cinematicMargin = 0.4f;
    [SerializeField] private float _cinematicMoveInDuration = 0.5f;
    [SerializeField] private float _cinematicMoveOutDuration = 0.5f;
    [SerializeField] private float _cinematicExtraHold = 0.4f;

    private Camera _camera;
    private float lastMouseX;
    private bool isDragging;
    private bool _focusing;
    private float _focusFrom;
    private float _focusTo;
    private float _focusTime;

    private bool _cinematic;
    private float _cinematicTime;
    private float _cinematicHold;
    private float _cinematicBaseSize;
    private float _cinematicZoomSize;
    private Vector3 _cinematicBasePosition;
    private Vector3 _cinematicZoomPosition;
    private Vector3 _cinematicEndPosition;
    private Action _cinematicComplete;

    private Camera Cam => _camera != null ? _camera : (_camera = GetComponent<Camera>());

    public bool IsCinematic => _cinematic;

    public override void DoRegistry() => ServiceLocator.Register<ICameraFocus>(this);

    private void OnDestroy() => ServiceLocator.Unregister<ICameraFocus>(this);

    public void FocusOn(Vector3 worldPosition)
    {
        if (_cinematic) return;

        _focusFrom = transform.position.x;
        _focusTo = GetFocusX(worldPosition);
        _focusTime = 0f;
        _focusing = true;
    }

    public float GetFocusX(Vector3 worldPosition)
    {
        float x = transform.position.x;

        if (TryGetCenterHit(transform.position, worldPosition.y, out Vector3 hit)) x += worldPosition.x - hit.x;

        return Mathf.Clamp(x, leftLimit.position.x, rightLimit.position.x);
    }

    public void PlayFocusCinematic(Bounds bounds, float revealDuration, Action onComplete = null)
    {
        if (_cinematic) CompleteCinematic();

        Vector3 position = transform.position;
        _cinematicBasePosition = position;
        _cinematicBaseSize = GetZoom();

        ComputeCinematicPose(bounds, out _cinematicZoomPosition, out _cinematicZoomSize);

        _cinematicEndPosition = new Vector3(Mathf.Clamp(_cinematicZoomPosition.x, leftLimit.position.x, rightLimit.position.x), position.y, position.z);
        _cinematicHold = Mathf.Max(0f, revealDuration) + _cinematicExtraHold;
        _cinematicTime = 0f;
        _cinematicComplete = onComplete;
        _cinematic = true;
        _focusing = false;
        isDragging = false;
    }

    public void ComputeCinematicPose(Bounds bounds, out Vector3 position, out float zoomSize)
    {
        Vector3 current = transform.position;
        Vector3 center = bounds.center;
        position = current;
        float baseZoom = GetZoom();

        if (TryGetCenterHit(current, center.y, out Vector3 hit))
        {
            position.x = current.x + center.x - hit.x;
            position.z = current.z + center.z - hit.z;
        }

        float maxZoom = Mathf.Max(_cinematicMinZoom, baseZoom * _cinematicMaxZoomRatio);
        zoomSize = Mathf.Clamp(GetFittingZoom(bounds, position), _cinematicMinZoom, maxZoom);
    }

    private float GetFittingZoom(Bounds bounds, Vector3 cameraPosition)
    {
        Camera cam = Cam;
        Quaternion inverse = Quaternion.Inverse(transform.rotation);
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        float aspect = Mathf.Max(0.01f, cam.aspect);
        float needed = 0f;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y,
                (i & 4) == 0 ? min.z : max.z);

            Vector3 local = inverse * (corner - cameraPosition);

            if (cam.orthographic) needed = Mathf.Max(needed, Mathf.Abs(local.y), Mathf.Abs(local.x) / aspect);
            else if (local.z > 0.01f) needed = Mathf.Max(needed, Mathf.Abs(local.y) / local.z, Mathf.Abs(local.x) / (local.z * aspect));
            else return GetZoom();
        }

        needed *= 1f + _cinematicMargin;

        return cam.orthographic ? needed : 2f * Mathf.Atan(needed) * Mathf.Rad2Deg;
    }

    private bool TryGetCenterHit(Vector3 cameraPosition, float planeY, out Vector3 hit)
    {
        hit = default;

        Camera cam = Cam;
        if (cam == null) return false;

        Vector3 forward = transform.forward;
        Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
        Ray ray = new Ray(cameraPosition, forward);

        if (!plane.Raycast(ray, out float enter)) return false;

        hit = ray.GetPoint(enter);
        return true;
    }

    private float GetZoom() => Cam.orthographic ? Cam.orthographicSize : Cam.fieldOfView;

    private void SetZoom(float value)
    {
        if (Cam.orthographic) Cam.orthographicSize = value;
        else Cam.fieldOfView = value;
    }

    private void Update()
    {
        if (_cinematic)
        {
            isDragging = false;
            UpdateCinematic();
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            lastMouseX = Input.mousePosition.x;
            isDragging = !IsPointerOverUI();
            if (isDragging) _focusing = false;
        }

        if (_focusing) UpdateFocus();

        if (!isDragging || !Input.GetMouseButton(0)) return;

        float delta = (lastMouseX - Input.mousePosition.x) / Screen.width * speed;
        lastMouseX = Input.mousePosition.x;

        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x + delta, leftLimit.position.x, rightLimit.position.x);
        transform.position = pos;
    }

    private void UpdateFocus()
    {
        _focusTime += Time.unscaledDeltaTime;

        float t = _focusDuration > 0f ? Mathf.Clamp01(_focusTime / _focusDuration) : 1f;
        float eased = 1f - (1f - t) * (1f - t) * (1f - t);

        Vector3 pos = transform.position;
        pos.x = Mathf.Lerp(_focusFrom, _focusTo, eased);
        transform.position = pos;

        if (t >= 1f) _focusing = false;
    }

    private void UpdateCinematic()
    {
        _cinematicTime += Time.unscaledDeltaTime;

        float moveIn = Mathf.Max(0.0001f, _cinematicMoveInDuration);
        float moveOut = Mathf.Max(0.0001f, _cinematicMoveOutDuration);
        float t = _cinematicTime;

        if (t < moveIn)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / moveIn);
            transform.position = Vector3.Lerp(_cinematicBasePosition, _cinematicZoomPosition, k);
            SetZoom(Mathf.Lerp(_cinematicBaseSize, _cinematicZoomSize, k));
            return;
        }

        t -= moveIn;

        if (t < _cinematicHold)
        {
            transform.position = _cinematicZoomPosition;
            SetZoom(_cinematicZoomSize);
            return;
        }

        t -= _cinematicHold;

        if (t < moveOut)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / moveOut);
            transform.position = Vector3.Lerp(_cinematicZoomPosition, _cinematicEndPosition, k);
            SetZoom(Mathf.Lerp(_cinematicZoomSize, _cinematicBaseSize, k));
            return;
        }

        CompleteCinematic();
    }

    private void CompleteCinematic()
    {
        _cinematic = false;
        transform.position = _cinematicEndPosition;
        SetZoom(_cinematicBaseSize);

        Action callback = _cinematicComplete;
        _cinematicComplete = null;
        callback?.Invoke();
    }

    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;

        return EventSystem.current.IsPointerOverGameObject(Input.touchCount > 0 ? Input.GetTouch(0).fingerId : -1);
    }
}
