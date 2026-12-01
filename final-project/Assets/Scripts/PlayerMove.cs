
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMove : MonoBehaviour
{
    public Rigidbody rb;
    public Transform playerCamera;

    public float moveSpeed = 10f;
    public float friction = 4f;
    public float brakingForce = 15f;

    public float jumpForce = 14f;

    private Vector3 movement;
    private bool isGrounded;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (Keyboard.current == null || rb == null)
            return;

        float horizontal = 0f;
        float vertical = 0f;

        if (Keyboard.current.aKey.isPressed)
            horizontal = -1f;

        if (Keyboard.current.dKey.isPressed)
            horizontal = 1f;

        if (Keyboard.current.wKey.isPressed)
            vertical = 1f;

        if (Keyboard.current.sKey.isPressed)
            vertical = -1f;

        Vector3 cameraForward = playerCamera.forward;
        Vector3 cameraRight = playerCamera.right;

        cameraForward.Normalize();
        cameraRight.Normalize();

        movement = (cameraForward * vertical + cameraRight * horizontal).normalized;

        // Jump
        if (Keyboard.current.spaceKey.wasPressedThisFrame
            && isGrounded)
        {
            rb.AddForce(
                Vector3.up * jumpForce,
                ForceMode.Impulse
            );

            isGrounded = false;
        }
    }

    void FixedUpdate()
    {
        if (rb == null)
            return;

        Vector3 horizontalVelocity = new Vector3(
            rb.linearVelocity.x,
            0f,
            rb.linearVelocity.z
        );

        if (movement.sqrMagnitude > 0f)
        {
            rb.AddForce(
                movement * moveSpeed,
                ForceMode.Acceleration
            );

            if (Vector3.Dot(horizontalVelocity, movement) < 0f)
            {
                rb.AddForce(
                    movement * brakingForce,
                    ForceMode.Acceleration
                );
            }
        }
        else
        {
            rb.AddForce(
                -horizontalVelocity * friction,
                ForceMode.Acceleration
            );

            if (horizontalVelocity.magnitude < 0.1f)
            {
                rb.linearVelocity = new Vector3(
                    0f,
                    rb.linearVelocity.y,
                    0f
                );
            }
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = true;
    }

    void OnCollisionStay(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = true;
    }

    void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = false;
    }
}