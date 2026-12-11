using UnityEngine;

[RequireComponent(typeof(PlayerMove2))]
public class PlayerCombat : MonoBehaviour
{
    [Header("Enemy Effectiveness")]
    public bool canKillWanderers = true;
    public bool canKillEvaders = true;
    public bool canKillAggressors = false;
    public bool canKillBoids = false;

    [Header("Enemy Damage")]
    public bool wanderersCanDamage = false;
    public bool evadersCanDamage = false;
    public bool aggressorsCanDamage = true;
    public bool boidsCanDamage = false;

    [Header("Current Status")]
    public int enemiesKilled;
    public int hitsTaken;

    [Header("Energy Rewards")]
    public float wandererReward = 10f, evaderReward = 15f, aggressorReward = 25f, boidReward = 0f;
    private PlayerMove2 playerMove;
    private EnergyManager energy;

    void Awake()
    {
        playerMove = GetComponent<PlayerMove2>();
        energy = GetComponent<EnergyManager>();
    }

    void OnTriggerEnter(Collider other)
    {
        RaceEnemy enemy = other.GetComponentInParent<RaceEnemy>();

        if (!playerMove.RaceFinished && enemy != null && !enemy.isDead && !playerMove.isHitStunned)
        {
            if (CanKill(enemy.enemyType))
            {
                enemy.Kill();
                enemiesKilled++;

                energy.AddEnergy(enemy.enemyType switch
                {
                    EnemyType.Wanderer => wandererReward,
                    EnemyType.Evader => evaderReward,
                    EnemyType.Aggressor => aggressorReward,
                    EnemyType.Boid => boidReward,
                    _ => 0f
                });
                playerMove.ApplyKillBoost();
            }
            else if (CanDamage(enemy.enemyType))
            {
                hitsTaken++;

                energy.TakeDamage();
                playerMove.TakeHit();
            }
        }
    }

    bool CanKill(EnemyType type)
    {
        return type switch
        {
            EnemyType.Wanderer => canKillWanderers,
            EnemyType.Evader => canKillEvaders,
            EnemyType.Aggressor => canKillAggressors,
            EnemyType.Boid => canKillBoids,
            _ => false
        };
    }

    bool CanDamage(EnemyType type)
    {
        return type switch
        {
            EnemyType.Wanderer => wanderersCanDamage,
            EnemyType.Evader => evadersCanDamage,
            EnemyType.Aggressor => aggressorsCanDamage,
            EnemyType.Boid => boidsCanDamage,
            _ => false
        };
    }
}

