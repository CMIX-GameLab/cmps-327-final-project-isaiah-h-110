
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
[RequireComponent(typeof(EnergyManager), typeof(TrickSystem))]
public class PlayerMove2 : MonoBehaviour
{
    private Rigidbody rb;
    private PlayerAudio sounds;
    public bool RaceFinished { get; private set; }
    private float finishDeceleration;
    private Collider playerCollider;
    private EnergyManager energy;
    private GemManager gems;
    public float NormalMaxSpeed => maxSpeed * (gems != null ? gems.SpeedMultiplier : 1f);
    public float NormalAcceleration => acceleration * (gems != null ? gems.AccelerationMultiplier : 1f);
    private TrickSystem tricks;
    private bool wasGrounded;
    public bool isLandingBoosting;
    [Header("Landing Trick Boost")]
    public float landingBoostMultiplier = 1.10f;
    public float landingBoostDuration = 0.5f;
    public float landingBoostRecoveryDuration = 1f;

    [Header("Ground Movement")]
    public float maxSpeed = 40f;
    public float acceleration = 20f;
    public float deceleration = 8f;
    public float brakingForce = 35f;
    public float reverseSpeed = 8f;
    public float turnSpeed = 100f;
    public float grip = 5f;

    [Header("Slope Handling")]
    public bool enableSlopeHandling = true;
    [Range(0f, 80f)] public float maximumSlopeAngle = 60f;
    [Range(0f, 1f)] public float slopeGravityCompensation = 1f;
    public float groundStickForce = 15f;
    public float groundProbeDistance = 0.15f;
    public float groundDetachSpeed = 2f;
    public float jumpGroundLockTime = 0.15f;
    [Header("Ground Snapping")]
    public bool enableGroundSnap = true;
    [Min(0f)] public float groundClearance = 0.05f;
    [Min(0f)] public float groundSnapDistance = 1.5f;
    [Min(0.1f)] public float groundSnapSpeed = 30f;
    [Min(0f)] public float groundNormalSmoothSpeed = 15f;
    [Min(0f)] public float groundSampleRadius = 0.35f;
    [Min(0f)] public float landingSnapDistance = 0.25f;
    private float groundLockTimer;
    private float groundHeightError;
    private bool GroundSnapActive => enableGroundSnap && enableSlopeHandling && isGrounded && !isWallRiding && !isGravitySuspended && groundLockTimer <= 0f;
    public Vector3 GroundNormal { get; private set; } = Vector3.up;
    public float GroundAngle => isGrounded ? Vector3.Angle(GroundNormal, Vector3.up) : 0f;
    private bool OnSurface => enableSlopeHandling && isGrounded;
    public float MeasuredSpeed => MovementVelocity(rb.linearVelocity).magnitude;

    Vector3 MovementVelocity(Vector3 velocity) => Vector3.ProjectOnPlane(velocity, OnSurface ? GroundNormal : Vector3.up);
    Vector3 MovementForward() => Vector3.ProjectOnPlane(rb.rotation * Vector3.forward, OnSurface ? GroundNormal : Vector3.up).normalized;
    Vector3 ComposeVelocity(Vector3 movement, Vector3 original) => OnSurface ? movement : movement + Vector3.up * original.y;

    [Header("Ground Boost")]
    public float boostMultiplier = 1.23f;
    public float boostDuration = 2f;
    public float boostCooldown = 3f;

    [Header("Air Boost")]
    public float airBoostMultiplier = 1.15f;
    public float airBoostDuration = 2f;
    public float airBoostGravityDuration = 0.5f;
    public int maxAirBoosts = 1;

    [Header("Boost Recovery")]
    public float boostRecoveryDuration = 3f;

    [Header("Kill Boost")]
    public float killBoostMultiplier = 1.10f;
    public float killBoostDuration = 0.5f;
    public float killBoostRecoveryDuration = 1f;
    [Min(0f)] public float killBoostExtensionDuration = 0.5f;

    [Header("Enemy Hit Recovery")]
    [Range(0f, 1f)] public float hitSpeedRetention = 0.66f;
    public float hitRecoveryDuration = 3f;
    public float hitMomentumLossDuration = 0.6f;
    [Min(1f)] public float hitMomentumLossStrength = 3f;

    [Header("Drifting")]
    public float driftSpeedRetention = 0.8f;
    public float driftGripMultiplier = 0.25f;
    public float driftTurnMultiplier = 1.5f;
    public float driftDeceleration = 20f;
    public float driftBoostMultiplier = 1.23f;
    public float driftBoostDuration = 1f;
    public float minimumDriftTime = 0.5f;
    public float minimumDriftSpeed = 20f;
    public float minimumDriftAngle = 30f;

    [Header("Braking")]
    public float brakeSpeed = 8f;
    public float brakeDeceleration = 60f;

    [Header("Jumping and Air Movement")]
    public float jumpForce = 7f;
    public float airMomentumLoss = 0.05f;
    public float airTurnMultiplier = 0.5f;
    public float airControl = 2.5f;
    public float airBraking = 8f;

    [Header("Airborne Gravity")]
    public bool enableAdaptiveGravity = true;
    [Min(1f)] public float jumpFallGravityMultiplier = 2.5f;
    [Min(1f)] public float naturalAirGravityMultiplier = 1.25f;
    [Min(0f)] public float naturalAirGravityGrowth = 1.5f;
    [Min(1f)] public float maximumNaturalAirGravity = 4f;
    [Min(1f)] public float wallKickGravityMultiplier = 1f;
    [Min(1f)] public float postAirBoostGravityMultiplier = 2.5f;
    [Min(0f)] public float postAirBoostGravityGrowth = 1f;
    [Min(1f)] public float maximumPostAirBoostGravity = 4f;

    private enum AirGravityMode { Natural, Jump, WallKick, PostAirBoost }
    private AirGravityMode airGravityMode;
    private float adaptiveGravityTime;
    public float CurrentGravityMultiplier { get; private set; } = 1f;

    [Header("Detection Layers")]
    public LayerMask groundLayer;
    public LayerMask wallLayer;

    [Header("Wall Riding")]
    public float wallDetectionDistance = 0.8f;
    public float wallRideDuration = 3f;
    public float wallMomentumLoss = 10f;
    public float wallInitialRise = 4f;
    public float wallSlideGravity = 6f;
    public float minimumWallSpeed = 5f;
    public float wallSnapSpeed = 12f;

    [Header("Wall Kicking")]
    public int maxWallKicks = 3;
    public float wallKickMultiplier = 1.15f;
    [Range(0f, 1f)] public float subsequentKickRetention = 0.75f;
    public float wallKickUpwardForce = 9f;
    [Range(0f, 90f)] public float wallKickAngle = 35f;
    public float wallReattachCooldown = 0.4f;
    public float maxWallKickSpeed = 65f;

    [Header("Current Status")]
    public float currentSpeed;
    public bool isGrounded;
    public bool isBoosting;
    public bool isAirBoosting;
    public bool isKillBoosting;
    public bool isBoostRecovering;
    public bool isGravitySuspended;
    public bool isHitStunned;
    public bool isDrifting;
    public bool isBraking;
    public bool driftCharged;
    public bool isWallRiding;

    public int wallKickCount;
    public int airBoostCount;

    public float airBoostTimer;
    public float airGravityTimer;
    public float killBoostTimer;
    public float boostRecoveryTimer;
    public float hitRecoveryTimer;
    public float wallRideTimer;
    public float wallRideSpeed;

    private float moveInput, turnInput;
    private float boostTimer, cooldownTimer;
    private float activeBoostSpeed;
    private float recoveryStartSpeed, activeRecoveryDuration;
    private float recoveryVisualStrength;
    private float hitEntrySpeed, hitTargetSpeed;
    private float driftTimer, driftEntrySpeed, driftAngle;
    private float wallCooldownTimer, wallVerticalSpeed;

    private bool jumpRequested, boostRequested, driftHeld;
    private bool airBoostPreviousGravity, previousGravity;

    private Vector3 airBoostDirection;
    private Vector3 wallNormal, wallDirection;

    private Collider activeWall, previousWall;

    public Vector3 TravelDirection
    {
        get
        {
            Vector3 velocity = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
            return velocity.sqrMagnitude > 1f ? velocity.normalized : transform.forward;
        }
    }

    public float BoostVisualStrength
    {
        get
        {
            if (isWallRiding || isHitStunned || (energy != null && energy.IsBurnout))
                return 0f;

            if (isLandingBoosting) return 0.35f;

            if (isBoosting || isAirBoosting)
                return 1f;

            if (isKillBoosting)
                return 0.35f;

            return isBoostRecovering ? recoveryVisualStrength * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(boostRecoveryTimer / Mathf.Max(activeRecoveryDuration, 0.01f))) : 0f;
        }
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        sounds = GetComponent<PlayerAudio>();
        playerCollider = GetComponent<Collider>();
        energy = GetComponent<EnergyManager>();
        gems = GetComponent<GemManager>();
        tricks = GetComponent<TrickSystem>();
    }

    [Header("Controller")]
    [Range(0.05f, 1f)] public float controllerBrakeThreshold = 0.15f;
    [Range(0.1f, 2f)] public float controllerSteeringSensitivity = 1f;
    private float controllerBrake;
    private bool controllerDriving;

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;
        moveInput = turnInput = controllerBrake = 0f;
        driftHeld = controllerDriving = false;
        if (RaceFinished || isHitStunned)
        {
            jumpRequested = boostRequested = false;
            return;
        }
        if (keyboard != null)
        {
            moveInput = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            turnInput = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            driftHeld = keyboard.eKey.isPressed;
            boostRequested |= keyboard.leftShiftKey.wasPressedThisFrame;
            jumpRequested |= keyboard.spaceKey.wasPressedThisFrame;
        }
        if (pad != null)
        {
            float throttle = pad.rightTrigger.ReadValue();
            float brake = pad.leftTrigger.ReadValue();
            float steer = Mathf.Clamp(pad.leftStick.x.ReadValue() * controllerSteeringSensitivity, -1f, 1f);
            if (Mathf.Abs(steer) > Mathf.Abs(turnInput)) turnInput = steer;
            if (throttle > 0.05f || brake >= controllerBrakeThreshold)
            {
                controllerDriving = true;
                controllerBrake = brake >= controllerBrakeThreshold ? brake : 0f;
                moveInput = throttle > 0.05f ? throttle : -controllerBrake;
                if (controllerBrake > 0f)
                {
                    if (!isGrounded) moveInput = -controllerBrake;
                    else if (isDrifting || (Mathf.Abs(turnInput) > 0.1f && MeasuredSpeed >= minimumDriftSpeed)) driftHeld = true;
                    else moveInput = -controllerBrake;
                }
            }
            boostRequested |= pad.rightShoulder.wasPressedThisFrame;
            if (pad.buttonSouth.wasPressedThisFrame && (isGrounded || isWallRiding)) jumpRequested = true;
        }
    }

    void FixedUpdate()
    {
        CheckGround();
        if (RaceFinished)
        {
            Vector3 velocity = rb.linearVelocity;
            rb.linearVelocity = ComposeVelocity(Vector3.MoveTowards(MovementVelocity(velocity), Vector3.zero, finishDeceleration * Time.fixedDeltaTime), velocity);
            rb.angularVelocity = Vector3.zero;
            if (GroundSnapActive) ApplyGroundSnap();
            else if (OnSurface && rb.useGravity) rb.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, GroundNormal), ForceMode.Acceleration);
            ApplyAdaptiveGravity();
            currentSpeed = MeasuredSpeed;
            return;
        }
        currentSpeed = MeasuredSpeed;
        bool boostActiveAtLanding = isBoosting || isAirBoosting || isKillBoosting;

        if (isGrounded)
        {
            airBoostCount = wallKickCount = 0;

            if (isWallRiding)
                ExitWallRide();

            if (isAirBoosting)
                EndAirBoost();

            RestoreAirGravity();
        }

        UpdateTimers();
        energy.Tick(this, currentSpeed, Time.fixedDeltaTime);
        if (isGrounded && !wasGrounded && tricks.Land() && energy.CanRewardBoost && !isHitStunned && !boostActiveAtLanding && !isBoosting && !isAirBoosting && !isKillBoosting)
        {
            ActivateBoost(landingBoostMultiplier, landingBoostDuration);
            isLandingBoosting = true;
            sounds?.Play(PlayerSound.LandingBoost);
        }
        wasGrounded = isGrounded;

        if (isHitStunned)
        {
            HandleHitRecovery();
        }
        else if (isWallRiding && jumpRequested)
        {
            WallKick();
        }
        else
        {
            CheckWall();

            if (isWallRiding)
            {
                HandleWallRide();
            }
            else
            {
                HandleDrift();
                HandleBoost();
                HandleSteering();
                HandleMovement();
                HandleJump();
            }
        }

        if (energy.IsBurnout)
        {
            Vector3 velocity = rb.linearVelocity;
            rb.linearVelocity = ComposeVelocity(Vector3.ClampMagnitude(MovementVelocity(velocity), energy.SpeedLimit), velocity);
            if (isWallRiding) wallRideSpeed = Mathf.Min(wallRideSpeed, energy.SpeedLimit);
        }
        if (GroundSnapActive) ApplyGroundSnap();
        else if (OnSurface && rb.useGravity)
        {
            rb.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, GroundNormal) * slopeGravityCompensation, ForceMode.Acceleration);
            rb.AddForce(-GroundNormal * Mathf.Max(0f, groundStickForce), ForceMode.Acceleration);
        }
        ApplyAdaptiveGravity();
        jumpRequested = boostRequested = false;
        currentSpeed = MeasuredSpeed;
    }

    void SetAirGravityMode(AirGravityMode mode)
    {
        airGravityMode = mode;
        adaptiveGravityTime = 0f;
    }

    void ApplyAdaptiveGravity()
    {
        CurrentGravityMultiplier = rb.useGravity ? 1f : 0f;
        if (isGrounded || isWallRiding)
        {
            SetAirGravityMode(AirGravityMode.Natural);
            return;
        }
        if (!enableAdaptiveGravity || isGravitySuspended || !rb.useGravity) return;

        float multiplier = airGravityMode switch
        {
            AirGravityMode.Jump => adaptiveGravityTime > 0f && rb.linearVelocity.y < 0f ? jumpFallGravityMultiplier : 1f,
            AirGravityMode.WallKick => wallKickGravityMultiplier,
            AirGravityMode.PostAirBoost => Mathf.Min(maximumPostAirBoostGravity, postAirBoostGravityMultiplier + postAirBoostGravityGrowth * adaptiveGravityTime),
            _ => Mathf.Min(maximumNaturalAirGravity, naturalAirGravityMultiplier + naturalAirGravityGrowth * adaptiveGravityTime)
        };
        CurrentGravityMultiplier = Mathf.Max(1f, multiplier);
        rb.AddForce(Physics.gravity * (CurrentGravityMultiplier - 1f), ForceMode.Acceleration);
        adaptiveGravityTime += Time.fixedDeltaTime;
    }

    // GROUND DETECTION

    void CheckGround()
    {
        groundLockTimer = Mathf.Max(0f, groundLockTimer - Time.fixedDeltaTime);
        bool previouslyGrounded = isGrounded;
        Vector3 previousNormal = GroundNormal;
        GroundNormal = Vector3.up;
        isGrounded = false;
        if (groundLockTimer > 0f || isGravitySuspended) return;

        if (enableSlopeHandling && enableGroundSnap)
        {
            CheckSnapGround(previouslyGrounded, previousNormal);
            return;
        }

        if (!enableSlopeHandling)
        {
            isGrounded = rb.linearVelocity.y <= 0.1f && Physics.Raycast(playerCollider.bounds.center, Vector3.down, playerCollider.bounds.extents.y + 0.15f, groundLayer, QueryTriggerInteraction.Ignore);
            return;
        }

        // A reduced-radius sphere probe follows the spherical player on inclines.
        float radius = Mathf.Min(playerCollider.bounds.extents.x, playerCollider.bounds.extents.y, playerCollider.bounds.extents.z);
        float probeRadius = radius * 0.9f;
        if (Physics.SphereCast(playerCollider.bounds.center, probeRadius, Vector3.down, out RaycastHit hit, (radius - probeRadius) / Mathf.Max(0.17f, Mathf.Cos(maximumSlopeAngle * Mathf.Deg2Rad)) + groundProbeDistance, groundLayer, QueryTriggerInteraction.Ignore)
            && Vector3.Angle(hit.normal, Vector3.up) <= maximumSlopeAngle
            && Vector3.Dot(rb.linearVelocity, hit.normal) <= groundDetachSpeed)
        {
            GroundNormal = hit.normal;
            isGrounded = true;
            // Rotate existing tangent momentum across changes in surface angle.
            if (previouslyGrounded)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(rb.linearVelocity, previousNormal);
                rb.linearVelocity = Quaternion.FromToRotation(previousNormal, GroundNormal) * tangent;
            }
        }
    }

    void CheckSnapGround(bool previouslyGrounded, Vector3 previousNormal)
    {
        Vector3 center = playerCollider.bounds.center;
        float radius = Mathf.Min(playerCollider.bounds.extents.x, playerCollider.bounds.extents.y, playerCollider.bounds.extents.z);
        float slopeCos = Mathf.Max(0.17f, Mathf.Cos(maximumSlopeAngle * Mathf.Deg2Rad));
        float reach = previouslyGrounded && !isWallRiding ? groundSnapDistance : landingSnapDistance;
        float lift = radius + groundSnapDistance;
        if (Physics.Raycast(center + Vector3.up * lift, Vector3.down, out RaycastHit hit, lift + (radius + groundClearance) / slopeCos + reach, groundLayer, QueryTriggerInteraction.Ignore)
            && Vector3.Dot(hit.normal, Vector3.up) >= slopeCos)
        {
            float error = hit.point.y + (radius + groundClearance) / hit.normal.y - center.y;
            if (Mathf.Abs(error) <= reach && (previouslyGrounded || Vector3.Dot(rb.linearVelocity, hit.normal) <= 0.1f))
            {
                Vector3 normal = hit.normal;
                float sample = Mathf.Min(groundSampleRadius, radius);
                Vector3 right = rb.rotation * Vector3.right * sample;
                Vector3 forward = rb.rotation * Vector3.forward * sample;
                if (sample > 0f)
                {
                    normal += SampleGroundNormal(center + right, lift, radius, hit);
                    normal += SampleGroundNormal(center - right, lift, radius, hit);
                    normal += SampleGroundNormal(center + forward, lift, radius, hit);
                    normal += SampleGroundNormal(center - forward, lift, radius, hit);
                }
                GroundNormal = previouslyGrounded ? Vector3.Slerp(previousNormal, normal.normalized, 1f - Mathf.Exp(-groundNormalSmoothSpeed * Time.fixedDeltaTime)) : normal.normalized;
                groundHeightError = error;
                isGrounded = true;
                if (previouslyGrounded) rb.linearVelocity = Quaternion.FromToRotation(previousNormal, GroundNormal) * Vector3.ProjectOnPlane(rb.linearVelocity, previousNormal);
            }
        }
    }

    Vector3 SampleGroundNormal(Vector3 center, float lift, float radius, RaycastHit reference)
    {
        if (Physics.Raycast(center + Vector3.up * lift, Vector3.down, out RaycastHit hit, lift + radius / Mathf.Max(0.17f, reference.normal.y) + groundSnapDistance + groundClearance, groundLayer, QueryTriggerInteraction.Ignore)
            && Vector3.Angle(hit.normal, Vector3.up) <= maximumSlopeAngle && Mathf.Abs(Vector3.Dot(hit.point - reference.point, reference.normal)) <= radius * 0.5f)
            return hit.normal;
        return Vector3.zero;
    }

    void ApplyGroundSnap()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 tangent = Vector3.ProjectOnPlane(rb.linearVelocity, GroundNormal);
        // Cancel gravity for this physics step without changing the Rigidbody gravity setting.
        if (rb.useGravity) rb.AddForce(-Physics.gravity, ForceMode.Acceleration);
        rb.linearVelocity = tangent + Vector3.up * Mathf.Clamp(groundHeightError / dt, -groundSnapSpeed, groundSnapSpeed);
    }

    public void SuspendGroundSnap(float duration)
    {
        groundLockTimer = Mathf.Max(groundLockTimer, duration);
        isGrounded = wasGrounded = false;
        ResetDrift();
        isBraking = false;
    }

    // TIMERS

    void UpdateTimers()
    {
        float dt = Time.fixedDeltaTime;

        cooldownTimer = Mathf.Max(0f, cooldownTimer - dt);
        wallCooldownTimer = Mathf.Max(0f, wallCooldownTimer - dt);

        if (isBoostRecovering)
            boostRecoveryTimer = Mathf.Max(0f, boostRecoveryTimer - dt);

        if (isBoosting)
        {
            boostTimer = Mathf.Max(0f, boostTimer - dt);

            if (boostTimer <= 0f)
            {
                isBoosting = false;
                StartBoostRecovery(isLandingBoosting ? landingBoostRecoveryDuration : boostRecoveryDuration, isLandingBoosting ? 0.35f : 1f);
                isLandingBoosting = false;
            }
        }

        if (isAirBoosting)
        {
            airBoostTimer = Mathf.Max(0f, airBoostTimer - dt);

            if (airBoostTimer <= 0f)
                EndAirBoost();
        }

        if (isKillBoosting)
        {
            killBoostTimer = Mathf.Max(0f, killBoostTimer - dt);

            if (killBoostTimer <= 0f)
            {
                isKillBoosting = false;
                StartBoostRecovery(killBoostRecoveryDuration, 0.35f);
            }
        }

        if (isGravitySuspended)
        {
            airGravityTimer = Mathf.Max(0f, airGravityTimer - dt);

            if (airGravityTimer <= 0f)
                RestoreAirGravity();
        }
    }

    // BOOST INPUT

    void HandleBoost()
    {
        if (boostRequested)
        {
            if (isGrounded && !isDrifting && !isBraking && !isBoosting && cooldownTimer <= 0f && energy.TryBoost(false))
            {
                ActivateBoost(boostMultiplier, boostDuration);
                cooldownTimer = boostCooldown;
                sounds?.Play(PlayerSound.GroundBoost);
            }
            else if (!isGrounded && !isWallRiding && !isAirBoosting && airBoostCount < maxAirBoosts && tricks.AirBoostUnlocked && energy.TryBoost(true))
            {
                StartAirBoost();
                sounds?.Play(PlayerSound.AirBoost);
            }
        }
    }

    // GROUND AND DRIFT BOOST

    void ActivateBoost(float multiplier, float duration)
    {
        CancelBoost();

        activeBoostSpeed = Mathf.Max(currentSpeed, maxSpeed * multiplier);
        boostTimer = duration;
        isBoosting = true;

        rb.linearVelocity = ComposeVelocity(MovementForward() * activeBoostSpeed, rb.linearVelocity);
    }

    // AIR BOOST

    void StartAirBoost()
    {
        CancelBoost();
        ResetDrift();

        isBraking = false;
        isAirBoosting = true;

        airBoostCount++;
        airBoostTimer = airBoostDuration;
        airGravityTimer = airBoostGravityDuration;
        SetAirGravityMode(AirGravityMode.PostAirBoost);

        activeBoostSpeed = Mathf.Max(currentSpeed, maxSpeed * boostMultiplier * airBoostMultiplier);
        airBoostDirection = Vector3.ProjectOnPlane(rb.rotation * Vector3.forward, Vector3.up).normalized;

        if (airGravityTimer > 0f)
        {
            airBoostPreviousGravity = rb.useGravity;
            rb.useGravity = false;
            isGravitySuspended = true;
        }

        rb.angularVelocity = Vector3.zero;
        rb.linearVelocity = airBoostDirection * activeBoostSpeed + Vector3.up * (isGravitySuspended ? 0f : rb.linearVelocity.y);
    }

    void EndAirBoost()
    {
        isAirBoosting = false;
        airBoostTimer = 0f;

        StartBoostRecovery(boostRecoveryDuration, 1f);
    }

    void RestoreAirGravity()
    {
        if (isGravitySuspended)
        {
            rb.useGravity = airBoostPreviousGravity;
            isGravitySuspended = false;
            airGravityTimer = 0f;
        }
    }

    // ENEMY KILL BOOST

    public void ApplyKillBoost()
    {
        if (!RaceFinished && !energy.IsBurnout && !isHitStunned && !isWallRiding && !isDrifting && !isBraking)
        {
            float extension = Mathf.Max(0f, killBoostExtensionDuration);
            if (isBoosting) boostTimer += extension;
            else if (isAirBoosting) airBoostTimer += extension;
            else if (isKillBoosting) killBoostTimer += extension;
            else if (energy.CanRewardBoost && !isGravitySuspended)
            {
                Vector3 velocity = rb.linearVelocity;
                Vector3 horizontalVelocity = MovementVelocity(velocity);
                float speed = Mathf.Max(horizontalVelocity.magnitude, maxSpeed * killBoostMultiplier);
                Vector3 direction = horizontalVelocity.sqrMagnitude > 0.01f ? horizontalVelocity.normalized : MovementForward();

                CancelBoost();
                activeBoostSpeed = speed;
                killBoostTimer = killBoostDuration;
                isKillBoosting = true;
                sounds?.Play(PlayerSound.KillBoost);
                rb.linearVelocity = ComposeVelocity(direction * speed, velocity);
            }
        }
    }

    // BOOST RECOVERY

    void StartBoostRecovery(float duration, float visualStrength)
    {
        recoveryStartSpeed = MeasuredSpeed;
        activeRecoveryDuration = Mathf.Max(0f, duration);
        boostRecoveryTimer = activeRecoveryDuration;
        recoveryVisualStrength = visualStrength;

        isBoostRecovering = recoveryStartSpeed > NormalMaxSpeed;
    }

    float GetRecoverySpeed()
    {
        float progress = activeRecoveryDuration > 0f ? 1f - Mathf.Clamp01(boostRecoveryTimer / activeRecoveryDuration) : 1f;

        return Mathf.Max(NormalMaxSpeed, Mathf.SmoothStep(recoveryStartSpeed, NormalMaxSpeed, progress));
    }

    void CancelBoost()
    {
        isBoosting = isAirBoosting = isKillBoosting = isBoostRecovering = isLandingBoosting = false;
        boostTimer = airBoostTimer = killBoostTimer = boostRecoveryTimer = 0f;

        RestoreAirGravity();
    }

    public void BeginBurnout()
    {
        sounds?.Play(PlayerSound.Burnout);
        if (isWallRiding) ExitWallRide();
        CancelBoost();
        ResetDrift();
        ClearHitStun();
    }

    public void ClearHitStun()
    {
        isHitStunned = false;
        hitRecoveryTimer = 0f;
    }

    // ENEMY HIT RECOVERY

    public void TakeHit()
    {
        if (!RaceFinished && !isHitStunned)
        {
            sounds?.Play(PlayerSound.Hit);
            if (gems != null) gems.LoseOnHit();
            hitEntrySpeed = MeasuredSpeed;
            hitTargetSpeed = Mathf.Min(hitEntrySpeed, NormalMaxSpeed * hitSpeedRetention);

            if (isWallRiding)
                ExitWallRide();

            CancelBoost();
            ResetDrift();

            isBraking = false;
            isHitStunned = true;
            hitRecoveryTimer = hitRecoveryDuration;

            moveInput = turnInput = 0f;
            jumpRequested = boostRequested = driftHeld = false;

            rb.angularVelocity = Vector3.zero;
            energy.ResolveHitBurnout(this);
        }
    }

    void HandleHitRecovery()
    {
        hitRecoveryTimer = Mathf.Max(0f, hitRecoveryTimer - Time.fixedDeltaTime);

        float elapsed = hitRecoveryDuration - hitRecoveryTimer;
        float lossDuration = Mathf.Max(0.01f, Mathf.Min(hitMomentumLossDuration, hitRecoveryDuration));
        float progress = Mathf.Clamp01(elapsed / lossDuration);
        float loss = 1f - Mathf.Pow(1f - progress, hitMomentumLossStrength);
        float targetSpeed = Mathf.Lerp(hitEntrySpeed, hitTargetSpeed, loss);

        Vector3 velocity = rb.linearVelocity;
        Vector3 horizontalVelocity = MovementVelocity(velocity);

        rb.angularVelocity = Vector3.zero;
        rb.linearVelocity = ComposeVelocity(Vector3.ClampMagnitude(horizontalVelocity, targetSpeed), velocity);

        if (hitRecoveryTimer <= 0f)
            isHitStunned = false;
    }

    // DRIFTING AND BRAKING

    void HandleDrift()
    {
        bool directionalInput = Mathf.Abs(turnInput) > 0.1f;
        bool canStartDrift = directionalInput && currentSpeed >= minimumDriftSpeed;
        bool canMaintainDrift = isDrifting && (moveInput > 0f || directionalInput);

        if (driftHeld && isGrounded)
        {
            if (energy.CanRewardBoost && (canStartDrift || canMaintainDrift))
            {
                if (!isDrifting)
                {
                    driftEntrySpeed = currentSpeed;
                    driftTimer = driftAngle = 0f;
                    driftCharged = false;

                    CancelBoost();
                }

                isDrifting = true;
                isBraking = false;

                driftTimer += Time.fixedDeltaTime;
                driftAngle += turnInput * turnSpeed * driftTurnMultiplier * Time.fixedDeltaTime;

                if (driftTimer >= minimumDriftTime && Mathf.Abs(driftAngle) >= minimumDriftAngle)
                    driftCharged = true;
            }
            else
            {
                ResetDrift();
                CancelBoost();

                isBraking = true;
            }
        }
        else
        {
            if (isDrifting && driftCharged && isGrounded && !driftHeld && energy.CanRewardBoost)
            {
                ActivateBoost(driftBoostMultiplier, driftBoostDuration);
                sounds?.Play(PlayerSound.DriftBoost);
            }

            ResetDrift();

            isBraking = false;
        }
    }

    void ResetDrift()
    {
        isDrifting = driftCharged = false;
        driftTimer = driftAngle = 0f;
    }

    // STEERING

    void HandleSteering()
    {
        if (isGravitySuspended)
        {
            rb.angularVelocity = Vector3.zero;
            rb.MoveRotation(Quaternion.LookRotation(airBoostDirection));
        }
        else
        {
            float multiplier = !isGrounded ? airTurnMultiplier : isDrifting ? driftTurnMultiplier : 1f;
            float turn = turnInput * turnSpeed * multiplier * Time.fixedDeltaTime;

            rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, turn, 0f));
        }
    }

    // MOVEMENT

    void HandleMovement()
    {
        Vector3 velocity = rb.linearVelocity;
        Vector3 horizontalVelocity = MovementVelocity(velocity);
        Vector3 forward = MovementForward();

        float dt = Time.fixedDeltaTime;

        if (isGravitySuspended)
        {
            float speed = Mathf.Max(0f, Vector3.Dot(horizontalVelocity, airBoostDirection));

            horizontalVelocity = airBoostDirection * speed;
            velocity.y = 0f;
        }
        else if (!isGrounded)
        {
            horizontalVelocity = HandleAirMovement(horizontalVelocity, forward, dt);
        }
        else if (isDrifting)
        {
            float targetSpeed = driftEntrySpeed * driftSpeedRetention;
            float speed = Mathf.MoveTowards(horizontalVelocity.magnitude, Mathf.Min(horizontalVelocity.magnitude, targetSpeed), driftDeceleration * dt);
            float driftGrip = 1f - Mathf.Exp(-grip * driftGripMultiplier * dt);

            horizontalVelocity = Vector3.Slerp(horizontalVelocity.normalized, forward, driftGrip).normalized * speed;
        }
        else if (isBraking)
        {
            float speed = Mathf.MoveTowards(horizontalVelocity.magnitude, Mathf.Min(horizontalVelocity.magnitude, brakeSpeed), brakeDeceleration * dt);

            horizontalVelocity = horizontalVelocity.normalized * speed;
        }
        else
        {
            horizontalVelocity = HandleGroundMovement(horizontalVelocity, forward, dt);
        }

        if (isBoostRecovering)
        {
            horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, GetRecoverySpeed());

            if (boostRecoveryTimer <= 0f || recoveryStartSpeed <= NormalMaxSpeed)
                isBoostRecovering = false;
        }

        rb.linearVelocity = ComposeVelocity(horizontalVelocity, velocity);
    }

    Vector3 HandleAirMovement(Vector3 horizontalVelocity, Vector3 forward, float dt)
    {
        float speed = horizontalVelocity.magnitude;

        if (!isAirBoosting && !isBoosting && !isKillBoosting && !isBoostRecovering)
            speed *= Mathf.Pow(1f - airMomentumLoss, dt);

        if (moveInput < 0f)
            speed = Mathf.MoveTowards(speed, 0f, airBraking * (controllerDriving ? controllerBrake : 1f) * dt);

        if (Mathf.Abs(turnInput) > 0.1f && speed > 0.01f)
        {
            float control = 1f - Mathf.Exp(-airControl * dt);

            horizontalVelocity = Vector3.Slerp(horizontalVelocity.normalized, forward, control).normalized * speed;
        }
        else
        {
            horizontalVelocity = horizontalVelocity.normalized * speed;
        }

        return horizontalVelocity;
    }

    Vector3 HandleGroundMovement(Vector3 horizontalVelocity, Vector3 forward, float dt)
    {
        bool boosting = isBoosting || isKillBoosting;

        float targetSpeed = boosting ? activeBoostSpeed : isBoostRecovering ? GetRecoverySpeed() : energy.IsBurnout ? NormalMaxSpeed * energy.burnoutSpeedMultiplier : NormalMaxSpeed;
        if (energy.IsBurnout && energy.BurnoutElapsed >= energy.burnoutDuration) targetSpeed = energy.SpeedLimit;
        float changeRate = boosting ? acceleration : NormalAcceleration;

        if (moveInput < 0f)
        {
            targetSpeed = -reverseSpeed;
            changeRate = brakingForce * (controllerDriving ? controllerBrake : 1f);
            if (controllerDriving) targetSpeed *= controllerBrake;
        }
        else if (moveInput == 0f && !boosting)
        {
            targetSpeed = 0f;
            changeRate = deceleration;
        }

        if (controllerDriving && moveInput > 0f && !boosting)
        {
            targetSpeed *= moveInput;
            changeRate *= moveInput;
        }

        float forwardSpeed = Vector3.Dot(horizontalVelocity, forward);
        Vector3 sidewaysVelocity = horizontalVelocity - forward * forwardSpeed;

        forwardSpeed = Mathf.MoveTowards(forwardSpeed, targetSpeed, changeRate * dt);
        sidewaysVelocity *= Mathf.Exp(-grip * dt);

        return forward * forwardSpeed + sidewaysVelocity;
    }

    // JUMPING

    void HandleJump()
    {
        if (jumpRequested && isGrounded)
        {
            SuspendGroundSnap(jumpGroundLockTime);
            SetAirGravityMode(AirGravityMode.Jump);
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);

        }
    }

    // WALL DETECTION

    void CheckWall()
    {
        if (isGrounded)
        {
            previousWall = null;
            wallCooldownTimer = 0f;
        }
        else if (isWallRiding)
        {
            if (DetectWall(-wallNormal, out RaycastHit hit) && hit.collider == activeWall)
            {
                wallNormal = hit.normal;
                SnapToWall(hit);
            }
            else
            {
                ExitWallRide();
            }
        }
        else if (!energy.IsBurnout && !energy.PendingBurnout && currentSpeed >= minimumWallSpeed && wallKickCount < maxWallKicks)
        {
            Vector3 right = rb.rotation * Vector3.right;

            if (DetectWall(right, out RaycastHit rightHit))
                StartWallRide(rightHit);
            else if (DetectWall(-right, out RaycastHit leftHit))
                StartWallRide(leftHit);
            else if (DetectWall(TravelDirection, out RaycastHit forwardHit))
                StartWallRide(forwardHit);
        }
    }

    bool DetectWall(Vector3 direction, out RaycastHit hit)
    {
        float radius = Mathf.Min(playerCollider.bounds.extents.x, playerCollider.bounds.extents.z) * 0.8f;

        bool detected = Physics.SphereCast(playerCollider.bounds.center, radius, direction, out hit, wallDetectionDistance + radius * 0.25f, wallLayer, QueryTriggerInteraction.Ignore);

        return detected && hit.collider.CompareTag("Wall") && Mathf.Abs(hit.normal.y) < 0.3f && (hit.collider != previousWall || wallCooldownTimer <= 0f);
    }

    // WALL RIDING

    void StartWallRide(RaycastHit hit)
    {
        Vector3 horizontalVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);

        wallRideSpeed = horizontalVelocity.magnitude;

        CancelBoost();
        ResetDrift();

        isBraking = false;

        activeWall = hit.collider;
        wallNormal = hit.normal;
        wallDirection = Vector3.Cross(wallNormal, Vector3.up).normalized;

        if (Vector3.Dot(wallDirection, horizontalVelocity) < 0f)
            wallDirection = -wallDirection;

        wallRideTimer = 0f;
        wallVerticalSpeed = wallInitialRise;

        previousGravity = rb.useGravity;
        rb.useGravity = false;

        isWallRiding = true;

        rb.angularVelocity = Vector3.zero;
        rb.linearVelocity = wallDirection * wallRideSpeed + Vector3.up * wallVerticalSpeed;

        SnapToWall(hit);
    }

    void SnapToWall(RaycastHit hit)
    {
        float radius = Mathf.Min(playerCollider.bounds.extents.x, playerCollider.bounds.extents.z);

        Vector3 desiredCenter = hit.point + wallNormal * (radius + 0.05f);
        Vector3 correction = Vector3.Project(desiredCenter - playerCollider.bounds.center, wallNormal);

        rb.MovePosition(rb.position + Vector3.ClampMagnitude(correction, wallSnapSpeed * Time.fixedDeltaTime));
    }

    void HandleWallRide()
    {
        float dt = Time.fixedDeltaTime;
        wallRideTimer += dt;

        Vector3 tangent = Vector3.Cross(wallNormal, Vector3.up).normalized;

        if (Vector3.Dot(tangent, wallDirection) < 0f)
            tangent = -tangent;

        wallDirection = tangent;

        if (wallRideTimer <= wallRideDuration)
        {
            float progress = Mathf.Clamp01(wallRideTimer / wallRideDuration);

            wallVerticalSpeed = Mathf.Lerp(wallInitialRise, 0f, progress);
        }
        else
        {
            wallRideSpeed = Mathf.MoveTowards(wallRideSpeed, 0f, wallMomentumLoss * dt);
            wallVerticalSpeed = -wallSlideGravity * (wallRideTimer - wallRideDuration);
        }

        rb.angularVelocity = Vector3.zero;
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(wallDirection), 1f - Mathf.Exp(-15f * dt)));
        rb.linearVelocity = wallDirection * wallRideSpeed + Vector3.up * wallVerticalSpeed;

        if (wallRideSpeed <= 0.01f)
            ExitWallRide();
    }

    // WALL KICKING

    void WallKick()
    {
        float multiplier = wallKickCount == 0 ? wallKickMultiplier : subsequentKickRetention;
        float kickSpeed = Mathf.Min(wallRideSpeed * multiplier, maxWallKickSpeed);
        float angle = wallKickAngle * Mathf.Deg2Rad;

        Vector3 outward = Vector3.ProjectOnPlane(wallNormal, Vector3.up).normalized;
        Vector3 kickDirection = (wallDirection * Mathf.Cos(angle) + outward * Mathf.Sin(angle)).normalized;

        wallKickCount++;
        sounds?.Play(PlayerSound.WallKick);
        groundLockTimer = jumpGroundLockTime;

        ExitWallRide();
        SetAirGravityMode(AirGravityMode.WallKick);

        rb.angularVelocity = Vector3.zero;
        rb.MoveRotation(Quaternion.LookRotation(kickDirection));
        rb.linearVelocity = kickDirection * kickSpeed + Vector3.up * wallKickUpwardForce;

        isGrounded = false;
    }

    void ExitWallRide()
    {
        previousWall = activeWall;
        wallCooldownTimer = wallReattachCooldown;

        isWallRiding = false;
        wallRideTimer = wallRideSpeed = wallVerticalSpeed = 0f;

        activeWall = null;
        rb.useGravity = previousGravity;
        SetAirGravityMode(AirGravityMode.Natural);
    }

    public void FinishRace(float braking)
    {
        RaceFinished = true;
        finishDeceleration = Mathf.Max(0.1f, braking);
        if (isWallRiding) ExitWallRide();
        CancelBoost();
        ResetDrift();
        ClearHitStun();
        isBraking = false;
        moveInput = turnInput = 0f;
        jumpRequested = boostRequested = driftHeld = false;
        tricks.Land();
    }

    void OnDisable()
    {
        if (isWallRiding)
            ExitWallRide();

        CancelBoost();
        SetAirGravityMode(AirGravityMode.Natural);

        isHitStunned = false;
        hitRecoveryTimer = 0f;
    }
}
