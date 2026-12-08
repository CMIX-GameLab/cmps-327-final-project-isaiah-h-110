using UnityEngine;
using System.Collections;

public enum GemType { Small, Medium, Large, Grand, Perfect }

[RequireComponent(typeof(Collider))]
public class GemCollect : MonoBehaviour
{
    public GemType gemType = GemType.Small;
    public AudioClip pickupSound;
    [Range(0f, 1f)] public float pickupVolume = 1f;
    [Min(0f)] public float respawnTime = 5f;
    private bool collected;

    void OnTriggerEnter(Collider other)
    {
        GemManager gems = other.GetComponentInParent<GemManager>();
        if (!collected && gems != null)
        {
            collected = true;
            int value = gemType switch
            {
                GemType.Small => 1,
                GemType.Medium => 5,
                GemType.Large => 10,
                GemType.Grand => 20,
                GemType.Perfect => 100,
                _ => 1
            };
            gems.Collect(value, value);
            if (pickupSound != null) AudioSource.PlayClipAtPoint(pickupSound, transform.position, pickupVolume);
            StartCoroutine(Respawn());
        }
    }
    IEnumerator Respawn()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        bool[] rendererStates = new bool[renderers.Length];
        bool[] colliderStates = new bool[colliders.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            rendererStates[i] = renderers[i].enabled;
            renderers[i].enabled = false;
        }
        for (int i = 0; i < colliders.Length; i++)
        {
            colliderStates[i] = colliders[i].enabled;
            colliders[i].enabled = false;
        }

        yield return new WaitForSeconds(Mathf.Max(0f, respawnTime));

        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].enabled = rendererStates[i];
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = colliderStates[i];
        collected = false;
    }
}
