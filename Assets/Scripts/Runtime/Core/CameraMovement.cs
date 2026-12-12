using UnityEngine;

public class CameraMovement : MonoBehaviour
{
    [SerializeField] private Transform leftLimit;
    [SerializeField] private Transform rightLimit;
    [SerializeField] private float speed = 10f;

    private float lastMouseX;

    private void Update()
    {
        if (Input.GetMouseButtonDown(0)) lastMouseX = Input.mousePosition.x;
        if (!Input.GetMouseButton(0)) return;

        float delta = (lastMouseX - Input.mousePosition.x) / Screen.width * speed;
        lastMouseX = Input.mousePosition.x;

        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x + delta, leftLimit.position.x, rightLimit.position.x);
        transform.position = pos;
    }
}
