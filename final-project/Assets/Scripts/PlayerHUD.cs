
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class PlayerHUD : MonoBehaviour
{
    [Header("Player References")]
    public PlayerMove2 playerMove;
    public PlayerCombat playerCombat;

    [Header("Speedometer")]
    public TMP_Text speedText;
    public TMP_Text statusText;
    public Image speedGauge;
    public float maximumGaugeSpeed = 70f;
    public bool useKilometersPerHour = true;

    [Header("Energy")]
    public Image energyFill;
    public TMP_Text energyText;

    [Header("Tricks")]
    public TMP_Text comboText;
    public TMP_Text airBoostStatus;
    public TMP_Text upArrow;
    public TMP_Text leftArrow;
    public TMP_Text downArrow;
    public TMP_Text rightArrow;

    [Header("Race Information")]
    public RaceManager raceManager;
    public TMP_Text lapText;
    public TMP_Text timeText;
    public TMP_Text positionText;

    [Header("Debug Telemetry")]
    public GameObject debugPanel;
    public TMP_Text telemetryText;

    [Header("HUD Colors")]
    public Color normalColor = Color.white;
    public Color boostColor = new Color(0.45f, 0.9f, 1f);
    public Color rewardColor = new Color(0.35f, 1f, 0.55f);
    public Color recoveryColor = new Color(1f, 0.8f, 0.3f);
    public Color hitColor = new Color(1f, 0.5f, 0.2f);
    public Color burnoutColor = new Color(1f, 0.25f, 0.25f);
    public Color inactiveColor = Color.gray;

    [Header("Gems (Optional)")]
    public TMP_Text gemText;
    private GemManager gems;
    private EnergyManager energy;
    private TrickSystem tricks;

    private Rigidbody rb;

    void Awake()
    {
        if (playerMove != null)
        {
            rb = playerMove.GetComponent<Rigidbody>();
            energy = playerMove.GetComponent<EnergyManager>();
            gems = playerMove.GetComponent<GemManager>();
            tricks = playerMove.GetComponent<TrickSystem>();

            if (playerCombat == null)
                playerCombat = playerMove.GetComponent<PlayerCombat>();
        }
    }

    void Start()
    {
        SetText(lapText, "LAP -- / --");
        SetText(timeText, "TIME 00:00.00");
        SetText(positionText, "POSITION --");
    }

    void LateUpdate()
    {
        if (playerMove != null && rb != null)
        {
            if (raceManager != null)
            {
                SetText(lapText, $"LAP {raceManager.CurrentLap} / {raceManager.TotalLaps}");
                SetText(timeText, $"TIME {RaceManager.FormatTime(raceManager.Elapsed)}");
            }
            UpdateSpeedometer();
            UpdateStatus();
            UpdateEnergy();
            SetText(gemText, $"GEMS {(gems != null ? gems.GemCount : 0)}");
            UpdateTricks();
            UpdateDebugPanel();
        }
    }

    // SPEEDOMETER

    void UpdateSpeedometer()
    {
        float speed = playerMove.MeasuredSpeed;

        SetText(speedText, useKilometersPerHour ? $"{speed * 3.6f:F0}\nKM/H" : $"{speed:F1}\nM/S");

        if (speedGauge != null)
            speedGauge.fillAmount = Mathf.Clamp01(speed / Mathf.Max(maximumGaugeSpeed, 0.01f));
    }

    // MOVEMENT STATUS

    void UpdateStatus()
    {
        string status = "NORMAL";
        Color color = normalColor;

        if (playerMove.RaceFinished)
        {
            status = "FINISHED";
            color = rewardColor;
        }
        else if (playerMove.isHitStunned)
        {
            status = "HIT STUN";
            color = hitColor;
        }
        else if (energy != null && energy.IsBurnout)
        {
            status = energy.BurnoutElapsed >= energy.burnoutDuration ? "BURNOUT RECOVERY" : "BURNOUT";
            color = burnoutColor;
        }
        else if (playerMove.isWallRiding)
        {
            status = "WALL RIDING";
            color = normalColor;
        }
        else if (playerMove.isAirBoosting)
        {
            status = "AIR BOOST";
            color = boostColor;
        }
        else if (playerMove.isKillBoosting)
        {
            status = "KILL BOOST";
            color = rewardColor;
        }
        else if (playerMove.isLandingBoosting)
        {
            status = "TRICK BOOST";
            color = rewardColor;
        }
        else if (playerMove.isBoosting)
        {
            status = "BOOSTING";
            color = boostColor;
        }
        else if (playerMove.isDrifting)
        {
            status = "DRIFTING";
            color = playerMove.driftCharged ? boostColor : normalColor;
        }
        else if (playerMove.isBraking)
        {
            status = "BRAKING";
            color = recoveryColor;
        }
        else if (playerMove.isBoostRecovering)
        {
            status = "RECOVERY";
            color = recoveryColor;
        }
        else if (!playerMove.isGrounded)
        {
            status = "AIRBORNE";
        }

        SetText(statusText, status);

        if (statusText != null)
            statusText.color = color;

        if (speedGauge != null)
            speedGauge.color = color;

        if (speedText != null)
            speedText.color = color;
    }

    // LIVE ENERGY AND TRICKS

    void UpdateEnergy()
    {
        if (energy == null) return;
        float ratio = energy.DisplayedEnergy / Mathf.Max(0.01f, energy.maximumEnergy);
        SetText(energyText, $"ENERGY {ratio * 100f:F0}%");
        if (energyFill != null)
        {
            energyFill.fillAmount = Mathf.Clamp01(ratio);
            energyFill.color = energy.IsBurnout || energy.Energy <= energy.minimumBoostEnergy ? burnoutColor : energy.Energy <= energy.groundBoostCost ? recoveryColor : boostColor;
        }
    }

    void UpdateTricks()
    {
        if (tricks == null || energy == null) return;
        SetArrowColor(upArrow, tricks.ArrowActive && tricks.LastDirection == 0);
        SetArrowColor(leftArrow, tricks.ArrowActive && tricks.LastDirection == 1);
        SetArrowColor(downArrow, tricks.ArrowActive && tricks.LastDirection == 2);
        SetArrowColor(rightArrow, tricks.ArrowActive && tricks.LastDirection == 3);
        SetText(comboText, $"{tricks.Combo} TRICK COMBO");
        string status = playerMove.isGrounded ? "GROUND" : playerMove.isWallRiding ? "WALL RIDING" : playerMove.airBoostCount >= playerMove.maxAirBoosts ? "USED" : !tricks.AirBoostUnlocked ? $"{tricks.Combo}/{tricks.tricksRequiredForAirBoost}" : !energy.CanBoost ? "NO ENERGY" : playerMove.isHitStunned ? "HIT STUN" : "READY";
        SetText(airBoostStatus, $"AIR BOOST: {status}");
        if (airBoostStatus != null) airBoostStatus.color = status == "READY" ? rewardColor : inactiveColor;
    }

    void SetArrowColor(TMP_Text arrow, bool active)
    {
        if (arrow != null)
            arrow.color = active ? boostColor : inactiveColor;
    }

    // DEBUG TELEMETRY

    void UpdateDebugPanel()
    {
        Keyboard keyboard = Keyboard.current;

        if (debugPanel != null && ((keyboard != null && keyboard.f3Key.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame)))
            debugPanel.SetActive(!debugPanel.activeSelf);

        if (telemetryText != null && (debugPanel == null || debugPanel.activeInHierarchy))
        {
            float speed = playerMove.MeasuredSpeed;
            float speedRatio = speed / Mathf.Max(playerMove.maxSpeed, 0.01f) * 100f;

            string movementState = playerMove.isWallRiding ? "Wall Riding" : playerMove.isGrounded ? "Grounded" : "Airborne";

            telemetryText.text =
                $"<b>DEBUG TELEMETRY</b>\n\n" +
                $"State: {movementState}\n" +
                $"Slope: {playerMove.GroundAngle:F1}°\n" +
                $"Base Speed: {playerMove.maxSpeed:F1} m/s\n" +
                $"Gems: {(gems != null ? gems.GemCount : 0)} | Bonus: {(gems != null ? (gems.SpeedMultiplier - 1f) * 100f : 0f):F1}%\n" +
                $"Current Speed: {speed:F1} m/s\n" +
                $"Speed Ratio: {speedRatio:F0}%\n" +
                $"Recovery: {playerMove.boostRecoveryTimer:F2}s\n" +
                $"Air Boost: {playerMove.airBoostTimer:F2}s\n" +
                $"Gravity: {playerMove.airGravityTimer:F2}s\n" +
                $"Kill Boost: {playerMove.killBoostTimer:F2}s\n" +
                $"Wall Ride: {playerMove.wallRideTimer:F2}s\n" +
                $"Wall Speed: {playerMove.wallRideSpeed:F1} m/s\n" +
                $"Wall Kicks: {playerMove.wallKickCount}/{playerMove.maxWallKicks}\n" +
                $"Air Boosts: {playerMove.airBoostCount}/{playerMove.maxAirBoosts}\n" +
                $"Drift Charged: {playerMove.driftCharged}\n" +
                $"Hit Stun: {playerMove.hitRecoveryTimer:F2}s\n" +
                $"Enemies Killed: {(playerCombat != null ? playerCombat.enemiesKilled : 0)}\n" +
                $"Hits Taken: {(playerCombat != null ? playerCombat.hitsTaken : 0)}\n" +
                $"Energy: {(energy != null ? energy.Energy : 0f):F1}\n" +
                $"Burnout: {(energy != null && energy.IsBurnout)}\n" +
                $"Tricks: {(tricks != null ? tricks.Combo : 0)}";
        }
    }

    // UI HELPERS

    void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value;
    }
}

