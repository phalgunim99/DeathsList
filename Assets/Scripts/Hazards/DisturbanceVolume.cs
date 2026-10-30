using UnityEngine;

/// <summary>Trigger around a cascade hazard. The player passing through nudges it (stage one).</summary>
[RequireComponent(typeof(Collider))]
public class DisturbanceVolume : MonoBehaviour
{
    [SerializeField] private CascadeHazard target;

    public CascadeHazard Target => target;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (target == null) target = GetComponentInParent<CascadeHazard>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (target == null) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead) return;
        target.Disturb();
    }

    private void OnDrawGizmos()
    {
        VolumeOverlap.DrawGizmo(GetComponent<Collider>(), new Color(1f, 0.6f, 0.9f));
    }
}
