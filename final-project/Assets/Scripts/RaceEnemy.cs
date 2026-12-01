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
    [Header("Enemy Settings")]
    public EnemyType enemyType;
    public float respawnTime = 4f;

    [Header("AI Components")]
    public MonoBehaviour[] aiScripts;

    [Header("Current Status")]
    public bool isDead;

    private Renderer[] enemyRenderers;
    private Collider[] enemyColliders;
    private Rigidbody rb;
    private NavMeshAgent agent;

    void Awake()
    {
        enemyRenderers = GetComponentsInChildren<Renderer>(true);
        enemyColliders = GetComponentsInChildren<Collider>(true);

        rb = GetComponent<Rigidbody>();
        agent = GetComponent<NavMeshAgent>();
    }

    public void Kill()
    {
        if (!isDead)
        {
            isDead = true;
            StartCoroutine(Respawn());
        }
    }

    IEnumerator Respawn()
    {
        Vector3 deathPosition = transform.position;
        Quaternion deathRotation = transform.rotation;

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

        isDead = false;
    }
}
