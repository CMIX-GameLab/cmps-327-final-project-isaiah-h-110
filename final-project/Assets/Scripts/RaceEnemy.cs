using UnityEngine;
using UnityEngine.AI;
using System.Collections;

public enum EnemyType
{
    Wanderer,
    Evader,
    Aggressor,
    Boid
}

public class RaceEnemy : MonoBehaviour
{
    public enum MovementMode { Roaming, Stationary }

    [Header("Enemy Settings")]
    public EnemyType enemyType;
    public MovementMode movementMode;
    public float respawnTime = 4f;

    [Header("Death Audio")]
    public AudioClip deathSound;
    [Range(0f, 1f)] public float deathVolume = 1f;

    [Header("AI Components")]
    public MonoBehaviour[] aiScripts = new MonoBehaviour[0];

    [Header("Current Status")]
    public bool isDead;

    private Renderer[] enemyRenderers;
    private Collider[] enemyColliders;
    private Rigidbody rb;
    private NavMeshAgent agent;

    private Vector3 spawnPosition;
    private Quaternion spawnRotation;

    void Awake()
    {
        enemyRenderers = GetComponentsInChildren<Renderer>(true);
        enemyColliders = GetComponentsInChildren<Collider>(true);

        rb = GetComponent<Rigidbody>();
        agent = GetComponent<NavMeshAgent>();
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        if (movementMode == MovementMode.Stationary) LockMovement();
    }

    void Start()
    {
        if (movementMode == MovementMode.Stationary) LockMovement();
    }

    void LateUpdate()
    {
        if (movementMode == MovementMode.Stationary && !isDead)
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
    }

    void LockMovement()
    {
        foreach (var script in aiScripts)
            if (script != null && script != this) script.enabled = false;
        if (agent != null) agent.enabled = false;
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
    }

    public void Kill()
    {
        if (!isDead)
        {
            isDead = true;

            if (deathSound != null)
                AudioSource.PlayClipAtPoint(deathSound, transform.position, deathVolume);

            StartCoroutine(Respawn());
        }
    }

    IEnumerator Respawn()
    {
        Vector3 deathPosition = movementMode == MovementMode.Stationary ? spawnPosition : transform.position;
        Quaternion deathRotation = movementMode == MovementMode.Stationary ? spawnRotation : transform.rotation;

        bool[] rendererStates = new bool[enemyRenderers.Length];
        bool[] colliderStates = new bool[enemyColliders.Length];
        bool[] scriptStates = new bool[aiScripts.Length];

        bool agentEnabled = agent != null && agent.enabled;
        bool wasKinematic = rb != null && rb.isKinematic;

        for (int i = 0; i < aiScripts.Length; i++)
        {
            if (aiScripts[i] != null && aiScripts[i] != this)
            {
                scriptStates[i] = aiScripts[i].enabled;
                aiScripts[i].enabled = false;
            }
        }

        if (agentEnabled)
            agent.enabled = false;

        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.isKinematic = true;
        }

        for (int i = 0; i < enemyRenderers.Length; i++)
        {
            rendererStates[i] = enemyRenderers[i].enabled;
            enemyRenderers[i].enabled = false;
        }

        for (int i = 0; i < enemyColliders.Length; i++)
        {
            colliderStates[i] = enemyColliders[i].enabled;
            enemyColliders[i].enabled = false;
        }

        yield return new WaitForSeconds(respawnTime);

        if (agentEnabled && NavMesh.SamplePosition(deathPosition, out NavMeshHit hit, 2f, agent.areaMask))
            deathPosition = hit.position;

        transform.SetPositionAndRotation(deathPosition, deathRotation);

        if (rb != null)
            rb.isKinematic = wasKinematic;

        if (agentEnabled)
            agent.enabled = true;

        for (int i = 0; i < enemyRenderers.Length; i++)
            enemyRenderers[i].enabled = rendererStates[i];

        for (int i = 0; i < enemyColliders.Length; i++)
            enemyColliders[i].enabled = colliderStates[i];

        for (int i = 0; i < aiScripts.Length; i++)
        {
            if (aiScripts[i] != null && aiScripts[i] != this)
                aiScripts[i].enabled = scriptStates[i];
        }

        if (movementMode == MovementMode.Stationary) LockMovement();
        isDead = false;
    }
}
