using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(EnergyManager))]
public class TrickSystem : MonoBehaviour
{
    public int tricksRequiredForAirBoost = 3, minimumLandingTricks = 1;
    public float firstReward = 5f, secondReward = 10f, thirdReward = 15f, additionalReward = 5f;
    public float trickCooldown = 0.15f, arrowFlashDuration = 0.25f;
    public int Combo { get; private set; }
    public int LastDirection { get; private set; } = -1;
    public bool ArrowActive => Time.time < flashUntil;
    public bool AirBoostUnlocked => Combo >= tricksRequiredForAirBoost;
    private float nextTrick, flashUntil;
    private PlayerMove2 move;
    private EnergyManager energy;

    void Awake()
    {
        move = GetComponent<PlayerMove2>();
        energy = GetComponent<EnergyManager>();
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;
        if (move == null || move.isGrounded || move.isWallRiding || move.isHitStunned || Time.time < nextTrick) return;
        int direction = keyboard == null ? -1 : keyboard.upArrowKey.wasPressedThisFrame ? 0 : keyboard.leftArrowKey.wasPressedThisFrame ? 1 : keyboard.downArrowKey.wasPressedThisFrame ? 2 : keyboard.rightArrowKey.wasPressedThisFrame ? 3 : -1;
        if (direction < 0 && pad != null)
            direction = pad.buttonNorth.wasPressedThisFrame ? 0 : pad.buttonWest.wasPressedThisFrame ? 1 : pad.buttonSouth.wasPressedThisFrame ? 2 : pad.buttonEast.wasPressedThisFrame ? 3 : -1;
        if (direction >= 0)
        {
            Combo++;
            LastDirection = direction;
            nextTrick = Time.time + Mathf.Max(0f, trickCooldown);
            flashUntil = Time.time + arrowFlashDuration;
            energy.AddEnergy(Combo == 1 ? firstReward : Combo == 2 ? secondReward : Combo == 3 ? thirdReward : additionalReward);
        }
    }

    public bool Land()
    {
        bool reward = Combo > 0 && Combo >= minimumLandingTricks;
        Combo = 0;
        LastDirection = -1;
        nextTrick = flashUntil = 0f;
        return reward;
    }
}
