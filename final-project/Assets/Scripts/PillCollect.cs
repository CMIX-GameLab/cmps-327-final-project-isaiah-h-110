using UnityEngine;

public class PillCollect : MonoBehaviour
{
    private AudioSource audioSource;
    private bool collected = false;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected)
            return;

        if (other.CompareTag("Player"))
        {
            collected = true;
            EndCondition  end = FindAnyObjectByType<EndCondition>();

            if (end != null)
            {
                end.CollectItem();
            }

            if (audioSource != null )
            {
                audioSource.Play();

                Destroy(gameObject, 2f);
            } else{
                Destroy(gameObject);
            }
        }

    }
}
