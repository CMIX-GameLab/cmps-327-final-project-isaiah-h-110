using UnityEngine;

public class GemVisual : MonoBehaviour
{
    [Header("Rotation")]
    public bool enableRotation = true;
    public float rotationSpeed = 45f;
    public Vector3 rotationAxis = Vector3.up;

    void Update()
    {
        if (enableRotation)
            transform.Rotate(rotationAxis.normalized, rotationSpeed * Time.deltaTime, Space.Self);
    }
}