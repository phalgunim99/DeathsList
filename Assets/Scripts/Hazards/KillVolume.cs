using UnityEngine;

/// <summary>
/// Trigger that kills the player, but only while its hazard is lethal.
/// Can be parented to a moving part (e.g. a falling object) so it only kills on contact.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class KillVolume : MonoBehaviour
{
    [SerializeField] private Hazard hazard;
    [Tooltip("Found once on Awake if left empty.")]
    [SerializeField] private GameRunner runner;

    private BoxCollider box;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        if (hazard == null) hazard = GetComponentInParent<Hazard>();
        if (runner == null) runner = FindFirstObjectByType<GameRunner>();
        if (runner == null) Debug.LogWarning($"{name}: no GameRunner in scene.", this);
    }

    private void FixedUpdate()
    {
        if (hazard == null || runner == null || !hazard.IsLethal) return;
        if (runner.Player == null || runner.Player.IsDead) return;

        if (VolumeOverlap.Contains(box, runner.PlayerCollider))
            runner.KillPlayer(hazard.name, hazard);
    }

    private void OnDrawGizmos()
    {
        var b = GetComponent<BoxCollider>();
        bool live = Application.isPlaying && hazard != null && hazard.IsLethal;
        VolumeOverlap.DrawGizmo(b, live ? Color.red : new Color(0.6f, 0f, 0f));
    }
}
