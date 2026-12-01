using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(NavMeshAgent))]
public class SteeringAgent : MonoBehaviour
{
    public enum SteeringBehavior
    {
        Seek, Pursuit, Arrive, Flee, Evade,
        Hide, Wander, ObstacleAvoidance, Patrol
    }

    public enum AgentState
    {
        Unaware, Aware
    }

    [Header("AI States")]
    public AgentState currentState = AgentState.Unaware;
    public SteeringBehavior unawareBehavior = SteeringBehavior.Wander;
    public SteeringBehavior awareBehavior = SteeringBehavior.Pursuit;
    public bool ignorePlayer = false;

    [Header("References")]
    public Transform target;
    public LayerMask obstacleLayer;
    public LayerMask groundLayer;
    public LayerMask sightBlockers;

    [Header("Player Detection")]
    public float sightRange = 20f;
    [Range(0f, 360f)] public float fieldOfView = 120f;
    public float eyeHeight = 0.5f;

    [Header("Behavior Memory")]
    public float loseSightDelay = 5f;
    public bool useGiveUpDistance = false;
    public float giveUpDistance = 35f;
    public float searchTurnSpeed = 90f;

    [Header("Movement")]
    public float maxSpeed = 6f;
    public float maxForce = 12f;
    public float stoppingDistance = 0.6f;
    public float slowingRadius = 5f;
    public float rotationSpeed = 8f;

    [Header("NavMesh")]
    public bool useNavMesh = true;
    public float navMeshSampleDistance = 4f;
    public float pathUpdateInterval = 0.25f;
    public float waypointReachDistance = 1f;

    [Header("Territory")]
    public bool limitTerritory = false;
    public float territoryRadius = 25f;
    public bool returnHomeAfterChase = true;

    [Header("Ground Detection")]
    public float groundCheckDistance = 2f;
    public float groundCheckHeight = 0.5f;

    [Header("Prediction")]
    public float predictionTime = 1.5f;

    [Header("Wander")]
    public float wanderDistance = 3f;
    public float wanderRadius = 2f;
    public float wanderJitter = 40f;
    public float wanderPointRadius = 12f;
    public float wanderPointInterval = 4f;

    [Header("Obstacle Avoidance")]
    public bool enableObstacleAvoidance = true;
    public float detectionDistance = 4f;
    public float avoidanceWeight = 3f;
    public float agentRadius = 0.5f;

    [Header("Hiding")]
    public float hidingOffset = 0.8f;
    public float hideSearchRadius = 50f;

    [Header("Patrol")]
    public Transform[] waypoints;
    public float waypointDistance = 1f;

    private Rigidbody rb;
    private NavMeshAgent navAgent;
    private Rigidbody targetRb;
    private Collider[] obstacles;

    private Vector3 homePosition;
    private Vector3 lastKnownPosition;
    private Vector3 lastKnownVelocity;
    private Vector3 wanderPoint;
    private Vector3 currentDestination;

    private float wanderAngle;
    private float wanderTimer;
    private float pathTimer;
    private float timeSinceLastSeen;

    private int waypointIndex;
    private bool hasSpottedPlayer;
    private bool canSeePlayer;
    private bool hasWanderPoint;
    private bool hasDestination;
    private bool searchingAtLastPosition;
    private bool hasValidPath;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        navAgent = GetComponent<NavMeshAgent>();

        rb.useGravity = true;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezeRotationX |
                         RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        navAgent.updatePosition = false;
        navAgent.updateRotation = false;
        navAgent.speed = maxSpeed;
        navAgent.acceleration = maxForce;
        navAgent.stoppingDistance = stoppingDistance;

        homePosition = transform.position;
        obstacles = new Collider[64];

        FindPlayer();
    }

    void Start()
    {
        if (useNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, navMeshSampleDistance, navAgent.areaMask))
        {
            if (!navAgent.isOnNavMesh)
                navAgent.Warp(hit.position);
        }

        if (navAgent.isOnNavMesh)
            navAgent.nextPosition = transform.position;
    }

    void FixedUpdate()
    {
        FindPlayer();
        UpdateAgentState();

        SteeringBehavior activeBehavior =
            currentState == AgentState.Aware ? awareBehavior : unawareBehavior;

        Vector3 threatPosition = canSeePlayer && target != null ?
            target.position : lastKnownPosition;

        Vector3 threatVelocity = canSeePlayer && targetRb != null ?
            Flat(targetRb.linearVelocity) : lastKnownVelocity;

        Vector3 steering = Vector3.zero;
        Vector3 desiredDestination = transform.position;
        bool needsDestination = false;
        bool arriveAtDestination = false;

        searchingAtLastPosition = false;

        switch (activeBehavior)
        {
            case SteeringBehavior.Seek:
                desiredDestination = threatPosition;
                needsDestination = true;
                break;

            case SteeringBehavior.Pursuit:
                if (canSeePlayer)
                    desiredDestination = threatPosition + threatVelocity * predictionTime;
                else
                    desiredDestination = lastKnownPosition;

                needsDestination = true;
                arriveAtDestination = !canSeePlayer;

                if (!canSeePlayer &&
                    Flat(lastKnownPosition - transform.position).magnitude <= stoppingDistance)
                    searchingAtLastPosition = true;
                break;

            case SteeringBehavior.Arrive:
                desiredDestination = threatPosition;
                needsDestination = true;
                arriveAtDestination = true;
                break;

            case SteeringBehavior.Flee:
                desiredDestination = GetEscapePosition(threatPosition);
                needsDestination = true;
                break;

            case SteeringBehavior.Evade:
                desiredDestination = GetEscapePosition(
                    threatPosition + threatVelocity * predictionTime);
                needsDestination = true;
                break;

            case SteeringBehavior.Hide:
                desiredDestination = GetHidingPosition(threatPosition);
                needsDestination = true;
                arriveAtDestination = true;
                break;

            case SteeringBehavior.Wander:
                if (useNavMesh && navAgent.isOnNavMesh)
                {
                    desiredDestination = GetWanderPoint();
                    needsDestination = true;
                    arriveAtDestination = true;
                }
                else
                {
                    steering = Wander();
                }
                break;

            case SteeringBehavior.ObstacleAvoidance:
                steering = AvoidObstacles();
                break;

            case SteeringBehavior.Patrol:
                desiredDestination = GetPatrolPoint();
                needsDestination = true;
                arriveAtDestination = true;
                break;
        }

        // Return unaware agents to their home territory.
        if (limitTerritory && currentState == AgentState.Unaware)
        {
            float homeDistance = Flat(transform.position - homePosition).magnitude;

            if (homeDistance > territoryRadius)
            {
                desiredDestination = homePosition;
                needsDestination = true;
                arriveAtDestination = true;
                hasWanderPoint = false;
            }
        }

        // Optional hard limit on chase destinations.
        if (limitTerritory && !returnHomeAfterChase &&
            currentState == AgentState.Aware && needsDestination)
        {
            desiredDestination = ClampToTerritory(desiredDestination);
        }

        if (needsDestination)
        {
            if (searchingAtLastPosition)
            {
                steering = SteerToward(Vector3.zero);
            }
            else if (useNavMesh && navAgent.isOnNavMesh)
            {
                steering = NavigateTo(desiredDestination, arriveAtDestination);
            }
            else
            {
                steering = arriveAtDestination ?
                    Arrive(desiredDestination) : Seek(desiredDestination);
            }
        }

        if (enableObstacleAvoidance &&
            activeBehavior != SteeringBehavior.ObstacleAvoidance)
        {
            Vector3 avoidance = AvoidObstacles();

            if (avoidance.sqrMagnitude > 0.001f)
                steering += avoidance * avoidanceWeight;
        }

        steering.y = 0f;
        steering = FollowSlope(steering);
        steering = Vector3.ClampMagnitude(steering, maxForce);

        rb.AddForce(steering, ForceMode.Acceleration);

        Vector3 horizontalVelocity = Flat(rb.linearVelocity);

        if (horizontalVelocity.magnitude > maxSpeed)
        {
            Vector3 limitedVelocity = horizontalVelocity.normalized * maxSpeed;

            rb.linearVelocity = new Vector3(
                limitedVelocity.x, rb.linearVelocity.y, limitedVelocity.z);
        }

        if (searchingAtLastPosition)
            RotateWhileSearching();
        else
            FaceMovementDirection();

        // Keep navigation's simulated position synchronized with physics.
        if (navAgent.isOnNavMesh)
            navAgent.nextPosition = transform.position;
    }

    // PLAYER REFERENCE
    void FindPlayer()
    {
        if (ignorePlayer)
            return;

        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");

            if (player != null)
                target = player.transform;
        }

        if (target != null && targetRb == null)
            targetRb = target.GetComponent<Rigidbody>();
    }

    // AI STATE MANAGEMENT
    void UpdateAgentState()
    {
        canSeePlayer = !ignorePlayer && CanSeePlayer();

        if (canSeePlayer)
        {
            currentState = AgentState.Aware;
            hasSpottedPlayer = true;
            timeSinceLastSeen = 0f;
            lastKnownPosition = target.position;
            lastKnownVelocity = targetRb != null ?
                Flat(targetRb.linearVelocity) : Vector3.zero;
            return;
        }

        if (hasSpottedPlayer && UsesBehaviorMemory())
        {
            timeSinceLastSeen += Time.fixedDeltaTime;

            float distance = Flat(lastKnownPosition - transform.position).magnitude;
            bool withinDistance = !useGiveUpDistance ||
                                  distance <= giveUpDistance;

            if (timeSinceLastSeen < loseSightDelay && withinDistance)
            {
                currentState = AgentState.Aware;
                return;
            }
        }

        if (currentState == AgentState.Aware)
        {
            hasWanderPoint = false;
            hasDestination = false;
        }

        currentState = AgentState.Unaware;
        hasSpottedPlayer = false;
    }

    bool UsesBehaviorMemory()
    {
        return awareBehavior == SteeringBehavior.Seek ||
               awareBehavior == SteeringBehavior.Pursuit ||
               awareBehavior == SteeringBehavior.Arrive ||
               awareBehavior == SteeringBehavior.Flee ||
               awareBehavior == SteeringBehavior.Evade ||
               awareBehavior == SteeringBehavior.Hide;
    }

    // FIELD OF VIEW AND LINE OF SIGHT
    bool CanSeePlayer()
    {
        if (target == null)
            return false;

        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 destination = target.position + Vector3.up * eyeHeight;
        Vector3 direction = destination - origin;

        if (direction.magnitude > sightRange)
            return false;

        Vector3 forward = Flat(transform.forward);
        Vector3 flatDirection = Flat(direction);

        if (forward.sqrMagnitude < 0.001f ||
            flatDirection.sqrMagnitude < 0.001f)
            return false;

        float dot = Vector3.Dot(
            forward.normalized, flatDirection.normalized);

        float threshold = Mathf.Cos(
            fieldOfView * 0.5f * Mathf.Deg2Rad);

        if (dot < threshold)
            return false;

        if (Physics.Raycast(origin, direction.normalized,
            direction.magnitude, sightBlockers,
            QueryTriggerInteraction.Ignore))
            return false;

        return true;
    }

    // NAVMESH PATHFINDING
    Vector3 NavigateTo(Vector3 destination, bool arrive)
    {
        pathTimer -= Time.fixedDeltaTime;

        if (!NavMesh.SamplePosition(destination, out NavMeshHit hit,
            navMeshSampleDistance, navAgent.areaMask))
        {
            hasValidPath = false;
            return SteerToward(Vector3.zero);
        }

        if (!hasDestination ||
            Flat(hit.position - currentDestination).magnitude > 0.75f ||
            pathTimer <= 0f)
        {
            currentDestination = hit.position;
            hasDestination = true;
            pathTimer = pathUpdateInterval;

            hasValidPath = navAgent.SetDestination(currentDestination);
        }

        if (!hasValidPath || navAgent.pathPending)
            return SteerToward(Vector3.zero);

        if (navAgent.pathStatus != NavMeshPathStatus.PathComplete)
            return SteerToward(Vector3.zero);

        Vector3 direction = Flat(navAgent.steeringTarget - transform.position);

        if (direction.sqrMagnitude < 0.001f)
            return SteerToward(Vector3.zero);

        float remaining = navAgent.remainingDistance;
        float desiredSpeed = maxSpeed;

        if (arrive && remaining < slowingRadius)
            desiredSpeed = maxSpeed * Mathf.Clamp01(
                remaining / Mathf.Max(slowingRadius, 0.01f));

        if (arrive && remaining <= stoppingDistance)
            desiredSpeed = 0f;

        return SteerToward(direction.normalized * desiredSpeed);
    }

    // TERRITORY
    Vector3 ClampToTerritory(Vector3 position)
    {
        Vector3 offset = Flat(position - homePosition);

        if (offset.magnitude <= territoryRadius)
            return position;

        Vector3 clamped = homePosition + offset.normalized * territoryRadius;
        clamped.y = position.y;

        return clamped;
    }

    // NAVMESH WANDERING
    Vector3 GetWanderPoint()
    {
        wanderTimer -= Time.fixedDeltaTime;

        if (!hasWanderPoint ||
            wanderTimer <= 0f ||
            Flat(wanderPoint - transform.position).magnitude <= waypointReachDistance)
        {
            Vector3 center = limitTerritory ?
                homePosition : transform.position;

            float radius = limitTerritory ?
                territoryRadius : wanderPointRadius;

            for (int i = 0; i < 12; i++)
            {
                Vector2 random = Random.insideUnitCircle * radius;
                Vector3 candidate = center + new Vector3(random.x, 0f, random.y);

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit,
                    navMeshSampleDistance, navAgent.areaMask))
                {
                    if (limitTerritory &&
                        Flat(hit.position - homePosition).magnitude > territoryRadius)
                        continue;

                    NavMeshPath path = new NavMeshPath();

                    if (!navAgent.CalculatePath(hit.position, path) ||
                        path.status != NavMeshPathStatus.PathComplete)
                        continue;

                    wanderPoint = hit.position;
                    hasWanderPoint = true;
                    wanderTimer = wanderPointInterval;
                    break;
                }
            }
        }

        return hasWanderPoint ? wanderPoint : transform.position;
    }

    // FLEE / EVADE DESTINATION
    Vector3 GetEscapePosition(Vector3 threatPosition)
    {
        Vector3 direction = Flat(transform.position - threatPosition);

        if (direction.sqrMagnitude < 0.001f)
            direction = -Flat(transform.forward);

        direction.Normalize();

        float escapeDistance = Mathf.Max(
            detectionDistance * 2f, wanderPointRadius);

        Vector3 destination = transform.position + direction * escapeDistance;

        if (limitTerritory && !returnHomeAfterChase)
            destination = ClampToTerritory(destination);

        return destination;
    }

    // HIDE DESTINATION
    Vector3 GetHidingPosition(Vector3 threatPosition)
    {
        int count = Physics.OverlapSphereNonAlloc(
            transform.position, hideSearchRadius,
            obstacles, obstacleLayer, QueryTriggerInteraction.Ignore);

        float closestDistance = float.MaxValue;
        Vector3 bestPosition = Vector3.zero;
        bool foundSpot = false;

        for (int i = 0; i < count; i++)
        {
            Collider obstacle = obstacles[i];

            if (obstacle == null)
                continue;

            Bounds bounds = obstacle.bounds;
            Vector3 direction = Flat(bounds.center - threatPosition);

            if (direction.sqrMagnitude < 0.001f)
                continue;

            direction.Normalize();

            float obstacleRadius = Mathf.Max(
                bounds.extents.x, bounds.extents.z);

            Vector3 hidingPosition = bounds.center +
                direction * (obstacleRadius + hidingOffset + agentRadius);

            hidingPosition.y = transform.position.y;

            Vector3 fromTarget = hidingPosition - threatPosition;

            if (!Physics.Raycast(threatPosition,
                fromTarget.normalized, out RaycastHit obstacleHit,
                fromTarget.magnitude, obstacleLayer,
                QueryTriggerInteraction.Ignore))
                continue;

            if (obstacleHit.collider != obstacle)
                continue;

            if (useNavMesh && navAgent.isOnNavMesh)
            {
                if (!NavMesh.SamplePosition(hidingPosition,
                    out NavMeshHit navHit, navMeshSampleDistance,
                    navAgent.areaMask))
                    continue;

                hidingPosition = navHit.position;

                NavMeshPath path = new NavMeshPath();

                if (!navAgent.CalculatePath(hidingPosition, path) ||
                    path.status != NavMeshPathStatus.PathComplete)
                    continue;
            }

            float distance = Flat(
                hidingPosition - transform.position).sqrMagnitude;

            if (distance < closestDistance)
            {
                closestDistance = distance;
                bestPosition = hidingPosition;
                foundSpot = true;
            }
        }

        return foundSpot ?
            bestPosition : GetEscapePosition(threatPosition);
    }

    // WAYPOINT PATROL
    Vector3 GetPatrolPoint()
    {
        if (waypoints == null || waypoints.Length == 0)
            return GetWanderPoint();

        Transform waypoint = waypoints[waypointIndex];

        if (waypoint == null)
            return transform.position;

        float distance = Flat(
            waypoint.position - transform.position).magnitude;

        if (distance <= waypointDistance)
        {
            waypointIndex = (waypointIndex + 1) % waypoints.Length;
            waypoint = waypoints[waypointIndex];
        }

        return waypoint != null ?
            waypoint.position : transform.position;
    }

    // ORIGINAL STEERING HELPERS
    Vector3 Flat(Vector3 vector)
    {
        vector.y = 0f;
        return vector;
    }

    Vector3 CurrentVelocity()
    {
        return Flat(rb.linearVelocity);
    }

    Vector3 SteerToward(Vector3 desiredVelocity)
    {
        return Vector3.ClampMagnitude(
            desiredVelocity - CurrentVelocity(), maxForce);
    }

    Vector3 Seek(Vector3 position)
    {
        Vector3 direction = Flat(position - transform.position);

        if (direction.sqrMagnitude < 0.001f)
            return SteerToward(Vector3.zero);

        return SteerToward(direction.normalized * maxSpeed);
    }

    Vector3 Arrive(Vector3 position)
    {
        Vector3 direction = Flat(position - transform.position);
        float distance = direction.magnitude;

        if (distance <= stoppingDistance)
            return SteerToward(Vector3.zero);

        float speed = distance < slowingRadius ?
            maxSpeed * (distance / Mathf.Max(slowingRadius, 0.01f)) :
            maxSpeed;

        return SteerToward(direction.normalized * speed);
    }

    Vector3 Wander()
    {
        wanderAngle += Random.Range(
            -wanderJitter, wanderJitter) *
            Mathf.Deg2Rad * Time.fixedDeltaTime;

        Vector3 forward = CurrentVelocity();

        if (forward.sqrMagnitude < 0.01f)
            forward = Flat(transform.forward);

        forward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 circleCenter = transform.position + forward * wanderDistance;

        Vector3 wanderTarget = circleCenter +
            forward * Mathf.Cos(wanderAngle) * wanderRadius +
            right * Mathf.Sin(wanderAngle) * wanderRadius;

        return Seek(wanderTarget);
    }

    // OBSTACLE AVOIDANCE
    Vector3 AvoidObstacles()
    {
        Vector3 forward = CurrentVelocity();

        if (forward.sqrMagnitude < 0.01f)
            forward = Flat(transform.forward);

        forward.Normalize();

        Vector3 origin = transform.position;
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        if (Physics.SphereCast(origin, agentRadius, forward,
            out RaycastHit hit, detectionDistance,
            obstacleLayer, QueryTriggerInteraction.Ignore))
        {
            Vector3 leftDirection = (forward - right).normalized;
            Vector3 rightDirection = (forward + right).normalized;

            bool leftBlocked = Physics.SphereCast(
                origin, agentRadius, leftDirection,
                out RaycastHit leftHit, detectionDistance,
                obstacleLayer, QueryTriggerInteraction.Ignore);

            bool rightBlocked = Physics.SphereCast(
                origin, agentRadius, rightDirection,
                out RaycastHit rightHit, detectionDistance,
                obstacleLayer, QueryTriggerInteraction.Ignore);

            float leftDistance = leftBlocked ?
                leftHit.distance : detectionDistance;

            float rightDistance = rightBlocked ?
                rightHit.distance : detectionDistance;

            Vector3 avoidDirection = leftDistance >
                rightDistance ? leftDirection : rightDirection;

            return SteerToward(avoidDirection * maxSpeed);
        }

        return Vector3.zero;
    }

    // SLOPE MOVEMENT
    Vector3 FollowSlope(Vector3 direction)
    {
        Vector3 origin = transform.position +
            Vector3.up * groundCheckHeight;

        if (Physics.Raycast(origin, Vector3.down,
            out RaycastHit hit, groundCheckDistance,
            groundLayer, QueryTriggerInteraction.Ignore))
        {
            return Vector3.ProjectOnPlane(direction, hit.normal);
        }

        return direction;
    }

    // ROTATION
    void FaceMovementDirection()
    {
        Vector3 direction = CurrentVelocity();

        if (direction.sqrMagnitude < 0.01f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        Quaternion rotation = Quaternion.Slerp(
            rb.rotation, targetRotation,
            rotationSpeed * Time.fixedDeltaTime);

        rb.MoveRotation(rotation);
    }

    void RotateWhileSearching()
    {
        Quaternion rotation = Quaternion.Euler(
            0f, searchTurnSpeed * Time.fixedDeltaTime, 0f);

        rb.MoveRotation(rb.rotation * rotation);
    }

    // DEBUG GIZMOS
    void OnDrawGizmosSelected()
    {
        Vector3 center = Application.isPlaying ?
            homePosition : transform.position;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectionDistance);

        if (limitTerritory)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(center, territoryRadius);
        }

        if (Application.isPlaying)
        {
            if (hasSpottedPlayer && !canSeePlayer)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(lastKnownPosition, 1f);
                Gizmos.DrawLine(transform.position, lastKnownPosition);
            }

            if (hasDestination)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(currentDestination, 0.5f);
            }

            if (hasWanderPoint)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawWireSphere(wanderPoint, 0.5f);
            }
        }
    }
}
