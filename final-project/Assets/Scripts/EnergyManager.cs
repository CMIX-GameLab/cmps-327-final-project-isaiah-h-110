using UnityEngine;

public class EnergyManager : MonoBehaviour
{
    [Header("Energy")]
    public float maximumEnergy = 100f, startingEnergy = 100f;
    public float groundBoostCost = 30f, airBoostCost = 30f, minimumBoostEnergy = 10f;
    public float hitCost = 20f, passiveDrain = 1f, meterResponse = 6f;
    [UnityEngine.Serialization.FormerlySerializedAs("driftDrain")]
    [Min(1f)] public float driftDrainMultiplier = 3f;
    [Header("Burnout")]
    [Range(0f, 1f)] public float burnoutSpeedMultiplier = 0.5f;
    public float burnoutDuration = 4f, recoveryDuration = 2f, restoredEnergy = 40f;
    public float momentumLossDuration = 0.6f, momentumLossStrength = 3f;
    public float Energy { get; private set; }
    public float DisplayedEnergy { get; private set; }
    public bool IsBurnout { get; private set; }
    public bool PendingBurnout { get; private set; }
    public float BurnoutElapsed { get; private set; }
    public float SpeedLimit { get; private set; }
    private float entrySpeed, recoveryStartEnergy;
    private PlayerMove2 player;
    private bool Finished => player != null && player.RaceFinished;
    public bool CanBoost => !Finished && !IsBurnout && !PendingBurnout && Energy > minimumBoostEnergy;
    public bool CanRewardBoost => !Finished && !IsBurnout && !PendingBurnout;

    void Awake()
    {
        player = GetComponent<PlayerMove2>();
        Energy = DisplayedEnergy = Mathf.Clamp(startingEnergy, 0f, Mathf.Max(0f, maximumEnergy));
    }

    void Update()
    {
        DisplayedEnergy = Mathf.Lerp(DisplayedEnergy, Energy, 1f - Mathf.Exp(-Mathf.Max(0.01f, meterResponse) * Time.deltaTime));
        if (Mathf.Abs(DisplayedEnergy - Energy) < 0.01f) DisplayedEnergy = Energy;
    }

    public bool TryBoost(bool airborne)
    {
        if (!CanBoost) return false;
        Energy = Mathf.Max(0f, Energy - Mathf.Max(0f, airborne ? airBoostCost : groundBoostCost));
        PendingBurnout = Energy <= 0f;
        return true;
    }

    public void AddEnergy(float amount)
    {
        if (Finished) return;
        Energy = Mathf.Clamp(Energy + Mathf.Max(0f, amount), 0f, Mathf.Max(0f, maximumEnergy));
    }

    public void TakeDamage()
    {
        if (!Finished) Energy = Mathf.Max(0f, Energy - Mathf.Max(0f, hitCost));
    }

    void StartBurnout(PlayerMove2 move, float speed)
    {
        PendingBurnout = false;
        IsBurnout = true;
        BurnoutElapsed = 0f;
        entrySpeed = speed;
        recoveryStartEnergy = Energy;
        SpeedLimit = Mathf.Max(speed, move.NormalMaxSpeed * burnoutSpeedMultiplier);
        move.BeginBurnout();
    }

    // Called after hit damage and hit state have both been applied.
    public void ResolveHitBurnout(PlayerMove2 move)
    {
        if (move.isHitStunned && (Energy <= 0f || PendingBurnout))
        {
            if (IsBurnout) move.ClearHitStun();
            else StartBurnout(move, move.MeasuredSpeed);
        }
    }

    // Called once per physics step by PlayerMove2, after its boost timers.
    public void Tick(PlayerMove2 move, float speed, float dt)
    {
        if (!IsBurnout)
        {
            if (!PendingBurnout && move.isGrounded)
                Energy = Mathf.Max(0f, Energy - Mathf.Max(0f, passiveDrain) * (move.isDrifting ? Mathf.Max(1f, driftDrainMultiplier) : 1f) * dt);
            ResolveHitBurnout(move);
            if (!IsBurnout && ((PendingBurnout && !move.isBoosting && !move.isAirBoosting) || (!PendingBurnout && Energy <= 0f)))
                StartBurnout(move, speed);
        }
        if (IsBurnout)
        {
            ResolveHitBurnout(move);
            float hold = Mathf.Max(0f, burnoutDuration);
            float recovery = Mathf.Max(0.01f, recoveryDuration);
            float reduced = move.NormalMaxSpeed * burnoutSpeedMultiplier;
            float previous = BurnoutElapsed;
            if (!move.isHitStunned) BurnoutElapsed += dt;
            if (BurnoutElapsed < hold)
                SpeedLimit = Mathf.Lerp(Mathf.Max(entrySpeed, reduced), reduced, 1f - Mathf.Pow(1f - Mathf.Clamp01(BurnoutElapsed / Mathf.Max(0.01f, momentumLossDuration)), Mathf.Max(1f, momentumLossStrength)));
            else
            {
                if (previous < hold) recoveryStartEnergy = Energy;
                float progress = Mathf.Clamp01((BurnoutElapsed - hold) / recovery);
                SpeedLimit = Mathf.SmoothStep(reduced, move.NormalMaxSpeed, progress);
                Energy = Mathf.Max(Energy, Mathf.SmoothStep(recoveryStartEnergy, Mathf.Clamp(restoredEnergy, 0f, maximumEnergy), progress));
                if (progress >= 1f) IsBurnout = false;
            }
        }
        else SpeedLimit = move.NormalMaxSpeed;
    }
}
