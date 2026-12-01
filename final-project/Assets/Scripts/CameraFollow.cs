using UnityEngine;
using UnityEngine.InputSystem;

public class CameraFollow : MonoBehaviour
{
    public Transform sphere;

    public float distance = 6f;
    public float height = 2f;
    public float lookHeight = 1f;
    public float mouseSensitivity = 0.15f;

    private float yaw;
    private float pitch = 15f;

    void Start()
    {
        yaw = transform.eulerAngles.y;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (Mouse.current == null)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();

        yaw += mouseDelta.x * mouseSensitivity;
        pitch -= mouseDelta.y * mouseSensitivity;

        pitch = Mathf.Clamp(pitch, -20f, 60f);
    }

    void LateUpdate()
    {
        if (sphere == null)
            return;

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        Vector3 targetPosition =
            sphere.position + Vector3.up * height;

        transform.position =
            targetPosition + rotation * new Vector3(0f, 0f, -distance);

        transform.LookAt(
            sphere.position + Vector3.up * lookHeight
        );
    }
}