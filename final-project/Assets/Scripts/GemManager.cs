using UnityEngine;

[RequireComponent(typeof(EnergyManager))]
public class GemManager : MonoBehaviour
{
    [Min(0)] public int startingGems;
    [Min(0f)] public float energyGainMultiplier = 1f;
    [Min(0f)] public float speedBonusPerGem = 0.001f;
    [Min(0f)] public float accelerationBonusPerGem = 0.001f;
    [Min(0)] public int maximumBonusGems = 100;
    [Min(0)] public int gemsLostPerHit = 40;
    public int GemCount { get; private set; }
    public float SpeedMultiplier => 1f + Mathf.Min(GemCount, maximumBonusGems) * speedBonusPerGem;
    public float AccelerationMultiplier => 1f + Mathf.Min(GemCount, maximumBonusGems) * accelerationBonusPerGem;
    private EnergyManager energy;

    void Awake()
    {
        energy = GetComponent<EnergyManager>();
        GemCount = Mathf.Max(0, startingGems);
    }

    public void Collect(int count, float energyPercent)
    {
        GemCount += Mathf.Min(Mathf.Max(0, count), int.MaxValue - GemCount);
        energy.AddEnergy(Mathf.Max(0f, energyPercent) * 0.01f * energy.maximumEnergy * Mathf.Max(0f, energyGainMultiplier));
    }

    public void LoseOnHit()
    {
        GemCount = Mathf.Max(0, GemCount - Mathf.Max(0, gemsLostPerHit));
    }
}
