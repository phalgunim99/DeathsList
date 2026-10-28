using UnityEngine;

/// <summary>
/// Trigger (box or sphere) that kills the player, but only while its hazard is lethal.
/// Can be parented to a moving part (e.g. a falling object) so it only kills on contact.
/// </summary>
[RequireComponent(typeof(Collider))]
public class KillVolume : MonoBehaviour
{
    [SerializeField] private Hazard hazard;
    [Tooltip("Found once on Awake if left empty.")]
    [SerializeField] private GameRunner runner;
    [Tooltip("Stay lethal after the hazard is Spent, for damage that stays visible (e.g. an open pit).")]
    [SerializeField] private bool lethalWhileSpent;

    private Collider volume;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        volume = GetComponent<Collider>();
        volume.isTrigger = true;
        if (hazard == null) hazard = GetComponentInParent<Hazard>();
        if (runner == null) runner = FindFirstObjectByType<GameRunner>();
        if (runner == null) Debug.LogWarning($"{name}: no GameRunner in scene.", this);
    }

    private bool IsLive =>
        hazard != null && (hazard.IsLethal || (lethalWhileSpent && hazard.CurrentState == Hazard.State.Spent));

    private void FixedUpdate()
    {
        if (runner == null || !IsLive) return;
        if (runner.Player == null || runner.Player.IsDead) return;

        if (VolumeOverlap.Contains(volume, runner.PlayerCollider))
            runner.KillPlayer(hazard.name, hazard);
    }

    private void OnDrawGizmos()
    {
        bool live = Application.isPlaying && IsLive;
        VolumeOverlap.DrawGizmo(GetComponent<Collider>(), live ? Color.red : new Color(0.6f, 0f, 0f));
    }
}
