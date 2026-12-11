using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class RaceCheckpoint : MonoBehaviour
{
    public RaceManager race;
    public bool requireForwardDirection = true;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        PlayerMove2 player = other.GetComponentInParent<PlayerMove2>();
        Rigidbody body = other.attachedRigidbody;
        if (race != null && player != null && body != null && (!requireForwardDirection || Vector3.Dot(body.linearVelocity, transform.forward) > 0.1f)) race.Cross(this, player);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, transform.forward * 8f);
    }
}
