using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow2 : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public PlayerMove2 playerMove;

    [Header("Camera Position")]
    public float distance = 7f;
    public float height = 3f;
    public float lookAhead = 5f;
    public float followSmoothTime = 0.08f;
    public float rotationSpeed = 10f;
    public float directionSmoothSpeed = 8f;

    [Header("Direction Blending")]
    [Range(0f, 1f)] public float driftDirectionBlend = 0.75f;
    [Range(0f, 1f)] public float airDirectionBlend = 0.85f;
    [Range(0f, 1f)] public float wallDirectionBlend = 0.9f;

    [Header("Wall Transition")]
    public float wallDirectionSmoothSpeed = 5f;
    public float wallBoostTransitionSpeed = 3f;

    [Header("Boost Effects")]
    public float normalFOV = 65f;
    public float boostFOV = 85f;
    public float boostDistance = 3f;
    public float fovSmoothSpeed = 4f;

    private Camera cam;
    private Vector3 cameraVelocity;
    private Vector3 followDirection;

    private float currentDistance;
    private float currentBoostStrength;

    void Start()
    {
        cam = GetComponent<Camera>();

        currentDistance = distance;
        cam.fieldOfView = normalFOV;

        if (target != null)
        {
            followDirection = target.forward;

            if (playerMove == null)
                playerMove = target.GetComponent<PlayerMove2>();
        }
    }

    void LateUpdate()
    {
        if (target != null)
        {
            float dt = Time.deltaTime;
            float blend = 0f;

            Vector3 desiredDirection = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;

            bool wallRiding = playerMove != null && playerMove.isWallRiding;
            float targetBoostStrength = playerMove != null ? playerMove.BoostVisualStrength : 0f;

            if (playerMove != null)
            {
                if (wallRiding)
                    blend = wallDirectionBlend;
                else if (!playerMove.isGrounded)
                    blend = airDirectionBlend;
                else if (playerMove.isDrifting)
                    blend = driftDirectionBlend;

                desiredDirection = Vector3.Slerp(desiredDirection, playerMove.TravelDirection, blend).normalized;
            }

            float directionSpeed = wallRiding ? wallDirectionSmoothSpeed : directionSmoothSpeed;
            float effectSpeed = wallRiding ? wallBoostTransitionSpeed : fovSmoothSpeed;

            followDirection = Vector3.Slerp(followDirection, desiredDirection, 1f - Mathf.Exp(-directionSpeed * dt)).normalized;

            currentBoostStrength = Mathf.Lerp(currentBoostStrength, targetBoostStrength, 1f - Mathf.Exp(-effectSpeed * dt));

            currentDistance = distance + boostDistance * currentBoostStrength;

            Vector3 desiredPosition = target.position - followDirection * currentDistance + Vector3.up * height;

            transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref cameraVelocity, followSmoothTime);

            Vector3 lookTarget = target.position + followDirection * lookAhead;
            Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - transform.position);

            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-rotationSpeed * dt));

            cam.fieldOfView = Mathf.Lerp(normalFOV, boostFOV, currentBoostStrength);
        }
    }
}
