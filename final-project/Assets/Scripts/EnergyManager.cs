using UnityEngine;

public class EnergyManager : MonoBehaviour
{
    [Header("Energy")]
    public float maximumEnergy = 100f, startingEnergy = 100f;
    public float groundBoostCost = 30f, airBoostCost = 30f, minimumBoostEnergy = 10f;
    public float hitCost = 20f, passiveDrain = 1f, meterResponse = 6f;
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
    public bool CanBoost => !IsBurnout && !PendingBurnout && Energy > minimumBoostEnergy;
    public bool CanRewardBoost => !IsBurnout && !PendingBurnout;

    void Awake()
    {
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
        Energy = Mathf.Clamp(Energy + Mathf.Max(0f, amount), 0f, Mathf.Max(0f, maximumEnergy));
    }

    public void TakeDamage()
    {
        Energy = Mathf.Max(0f, Energy - Mathf.Max(0f, hitCost));
    }

    // Called once per physics step by PlayerMove2, after its boost timers.
    public void Tick(PlayerMove2 move, float speed, float dt)
    {
        if (!IsBurnout)
        {
            if (!PendingBurnout && move.isGrounded)
                Energy = Mathf.Max(0f, Energy - Mathf.Max(0f, passiveDrain) * dt);
            if ((PendingBurnout && (!move.isBoosting && !move.isAirBoosting || move.isHitStunned)) || (!PendingBurnout && Energy <= 0f))
            {
                PendingBurnout = false;
                IsBurnout = true;
                BurnoutElapsed = 0f;
                entrySpeed = speed;
                recoveryStartEnergy = Energy;
                move.BeginBurnout();
            }
        }
        if (IsBurnout)
        {
            float hold = Mathf.Max(0f, burnoutDuration);
            float recovery = Mathf.Max(0.01f, recoveryDuration);
            float reduced = move.maxSpeed * burnoutSpeedMultiplier;
            float previous = BurnoutElapsed;
            if (!move.isHitStunned) BurnoutElapsed += dt;
            if (BurnoutElapsed < hold)
                SpeedLimit = Mathf.Lerp(Mathf.Max(entrySpeed, reduced), reduced, 1f - Mathf.Pow(1f - Mathf.Clamp01(BurnoutElapsed / Mathf.Max(0.01f, momentumLossDuration)), Mathf.Max(1f, momentumLossStrength)));
            else
            {
                if (previous < hold) recoveryStartEnergy = Energy;
                float progress = Mathf.Clamp01((BurnoutElapsed - hold) / recovery);
                SpeedLimit = Mathf.SmoothStep(reduced, move.maxSpeed, progress);
                Energy = Mathf.Max(Energy, Mathf.SmoothStep(recoveryStartEnergy, Mathf.Clamp(restoredEnergy, 0f, maximumEnergy), progress));
                if (progress >= 1f) IsBurnout = false;
            }
        }
        else SpeedLimit = move.maxSpeed;
    }
}
