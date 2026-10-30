using UnityEngine;

/// <summary>Trigger placed up-street of a hazard. When the player enters, the hazard arms.</summary>
[RequireComponent(typeof(Collider))]
public class ArmingVolume : MonoBehaviour
{
    [SerializeField] private Hazard hazard;
    [SerializeField] private Color gizmoColor = new Color(1f, 0.85f, 0.1f);

    public Hazard Target => hazard;

    /// <summary>Points this volume at a hazard. Used when hazards are spawned at runtime.</summary>
    public void SetTarget(Hazard target) => hazard = target;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (hazard == null)
            Debug.LogWarning($"{name}: no hazard assigned.", this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hazard == null) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead) return;
        hazard.Arm();
    }

    private void OnDrawGizmos()
    {
        var volume = GetComponent<Collider>();
        VolumeOverlap.DrawGizmo(volume, gizmoColor);

        // Show which hazard this volume arms.
        if (hazard != null)
        {
            Gizmos.color = gizmoColor;
            Gizmos.DrawLine(volume.bounds.center, hazard.transform.position);
            Gizmos.DrawWireSphere(hazard.transform.position, 0.25f);
        }
    }
}
