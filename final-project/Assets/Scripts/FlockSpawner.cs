using UnityEngine;

public class FlockSpawner : MonoBehaviour
{
    public GameObject boidPrefab;
    public int boidCount = 30;
    public float spawnRadius = 15f;

    void Awake()
    {
        if (boidPrefab != null)
        {
            for (int i = 0; i < boidCount; i++)
            {
                Vector2 position = Random.insideUnitCircle * spawnRadius;
                Vector3 spawnPosition = transform.position + new Vector3(position.x, 0f, position.y);
                Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                Instantiate(boidPrefab, spawnPosition, rotation);
            }
        }
    }
}

