using UnityEngine;

/// <summary>Trigger covering the junction where the routes converge.</summary>
[RequireComponent(typeof(Collider))]
public class JunctionTrigger : MonoBehaviour
{
    [Tooltip("Found once on Awake if left empty.")]
    [SerializeField] private BlockDirector director;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (director == null) director = FindFirstObjectByType<BlockDirector>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (director == null) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead) return;
        director.ReachJunction();
    }

    private void OnDrawGizmos()
    {
        VolumeOverlap.DrawGizmo(GetComponent<Collider>(), new Color(0.3f, 0.6f, 1f));
    }
}
