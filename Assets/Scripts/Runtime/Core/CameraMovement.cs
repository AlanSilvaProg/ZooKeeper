using UnityEngine;
using UnityEngine.EventSystems;

public class CameraMovement : MonoBehaviour
{
    [SerializeField] private Transform leftLimit;
    [SerializeField] private Transform rightLimit;
    [SerializeField] private float speed = 10f;

    private float lastMouseX;
    private bool isDragging;

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            lastMouseX = Input.mousePosition.x;
            isDragging = !IsPointerOverUI();
        }

        if (!isDragging || !Input.GetMouseButton(0)) return;

        float delta = (lastMouseX - Input.mousePosition.x) / Screen.width * speed;
        lastMouseX = Input.mousePosition.x;

        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x + delta, leftLimit.position.x, rightLimit.position.x);
        transform.position = pos;
    }

    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;

        return EventSystem.current.IsPointerOverGameObject(Input.touchCount > 0 ? Input.GetTouch(0).fingerId : -1);
    }
}
