using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Boid : MonoBehaviour
{
    [Header("Movement")]
    public float maxSpeed = 5f;
    public float maxForce = 8f;
    public float neighborRadius = 5f;
    public float separationRadius = 2f;

    [Header("Behavior Weights")]
    public float separationWeight = 2.5f;
    public float cohesionWeight = 1f;
    public float alignmentWeight = 1.5f;

    [Header("Wall Avoidance")]
    public LayerMask obstacleLayer;
    public float detectionDistance = 5f;
    public float avoidanceWeight = 4f;
    public float boidRadius = 0.4f;

    private Rigidbody rb;
    private Boid[] flock;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
    }

    void Start()
    {
        flock = FindObjectsByType<Boid>();
        rb.linearVelocity = transform.forward * maxSpeed;
    }

    void FixedUpdate()
    {
        Vector3 separation = Separation();
        Vector3 cohesion = Cohesion();
        Vector3 alignment = Alignment();
        Vector3 avoidance = AvoidWalls();

        Vector3 steering = separation * separationWeight + cohesion * cohesionWeight + alignment * alignmentWeight + avoidance * avoidanceWeight;

        steering = Vector3.ClampMagnitude(steering, maxForce);
        rb.AddForce(steering, ForceMode.Acceleration);
        rb.linearVelocity = Vector3.ClampMagnitude(rb.linearVelocity, maxSpeed);

        if (rb.linearVelocity.sqrMagnitude > 0.01f)
            rb.MoveRotation(Quaternion.LookRotation(rb.linearVelocity));
    }

    // A. SEPARATION
    Vector3 Separation()
    {
        Vector3 direction = Vector3.zero;
        int count = 0;

        foreach (Boid other in flock)
        {
            if (other == this) continue;

            Vector3 difference = transform.position - other.transform.position;
            float distance = difference.magnitude;

            if (distance > 0f && distance < separationRadius)
            {
                direction += difference.normalized / distance;
                count++;
            }
        }

        if (count > 0)
            direction /= count;

        return Steer(direction);
    }

    // B. COHESION
    Vector3 Cohesion()
    {
        Vector3 center = Vector3.zero;
        int count = 0;

        foreach (Boid other in flock)
        {
            if (other == this) continue;

            float distance = Vector3.Distance(transform.position, other.transform.position);

            if (distance < neighborRadius)
            {
                center += other.transform.position;
                count++;
            }
        }

        if (count > 0)
            center = center / count - transform.position;

        return Steer(center);
    }

    // C. ALIGNMENT
    Vector3 Alignment()
    {
        Vector3 averageVelocity = Vector3.zero;
        int count = 0;

        foreach (Boid other in flock)
        {
            if (other == this) continue;

            float distance = Vector3.Distance(transform.position, other.transform.position);

            if (distance < neighborRadius)
            {
                averageVelocity += other.rb.linearVelocity;
                count++;
            }
        }

        if (count > 0)
            averageVelocity /= count;

        return Steer(averageVelocity);
    }

    // D. WALL AVOIDANCE
    Vector3 AvoidWalls()
    {
        Vector3 forward = rb.linearVelocity;

        if (forward.sqrMagnitude < 0.01f)
            forward = transform.forward;

        forward.y = 0f;
        forward.Normalize();

        Vector3 avoidance = Vector3.zero;

        if (Physics.SphereCast(transform.position, boidRadius, forward, out RaycastHit hit, detectionDistance, obstacleLayer, QueryTriggerInteraction.Ignore))
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 leftDirection = (forward - right).normalized;
            Vector3 rightDirection = (forward + right).normalized;

            bool leftBlocked = Physics.SphereCast(transform.position, boidRadius, leftDirection, out RaycastHit leftHit, detectionDistance, obstacleLayer, QueryTriggerInteraction.Ignore);
            bool rightBlocked = Physics.SphereCast(transform.position, boidRadius, rightDirection, out RaycastHit rightHit, detectionDistance, obstacleLayer, QueryTriggerInteraction.Ignore);

            float leftDistance = leftBlocked ? leftHit.distance : detectionDistance;
            float rightDistance = rightBlocked ? rightHit.distance : detectionDistance;
            Vector3 avoidDirection = leftDistance > rightDistance ? leftDirection : rightDirection;

            avoidance = Steer(avoidDirection);
        }

        return avoidance;
    }

    // STEERING HELPER
    Vector3 Steer(Vector3 direction)
    {
        Vector3 steering = Vector3.zero;

        if (direction.sqrMagnitude > 0.001f)
        {
            Vector3 desiredVelocity = direction.normalized * maxSpeed;
            steering = Vector3.ClampMagnitude(desiredVelocity - rb.linearVelocity, maxForce);
        }

        return steering;
    }
}
