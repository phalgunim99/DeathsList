using UnityEngine;

/// <summary>Trigger placed up-street of a hazard. When the player enters, the hazard arms.</summary>
[RequireComponent(typeof(BoxCollider))]
public class ArmingVolume : MonoBehaviour
{
    [SerializeField] private Hazard hazard;
    [SerializeField] private Color gizmoColor = new Color(1f, 0.85f, 0.1f);

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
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
        var box = GetComponent<BoxCollider>();
        VolumeOverlap.DrawGizmo(box, gizmoColor);

        // Show which hazard this volume arms.
        if (hazard != null)
        {
            Gizmos.color = gizmoColor;
            Gizmos.DrawLine(box.bounds.center, hazard.transform.position);
            Gizmos.DrawWireSphere(hazard.transform.position, 0.25f);
        }
    }
}
