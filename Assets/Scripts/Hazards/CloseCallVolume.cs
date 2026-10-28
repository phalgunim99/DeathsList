using UnityEngine;

/// <summary>
/// A larger trigger (box or sphere) around a hazard's danger zone. If the player is
/// inside it at the moment the hazard fires, and is still alive when the lethal window
/// ends, they get the clock's close-call bonus.
/// </summary>
[RequireComponent(typeof(Collider))]
public class CloseCallVolume : MonoBehaviour
{
    [SerializeField] private Hazard hazard;
    [Tooltip("Found once on Awake if left empty.")]
    [SerializeField] private GameRunner runner;

    private Collider volume;
    private bool playerWasNear;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        volume = GetComponent<Collider>();
        volume.isTrigger = true;
        if (runner == null) runner = FindFirstObjectByType<GameRunner>();
    }

    private void OnEnable()
    {
        if (hazard == null) return;
        hazard.Armed += OnArmed;
        hazard.Fired += OnFired;
        hazard.Spent += OnSpent;
    }

    private void OnDisable()
    {
        if (hazard == null) return;
        hazard.Armed -= OnArmed;
        hazard.Fired -= OnFired;
        hazard.Spent -= OnSpent;
    }

    private void OnArmed(Hazard h) => playerWasNear = false;

    private void OnFired(Hazard h)
    {
        playerWasNear = runner != null && runner.Player != null && !runner.Player.IsDead
                        && VolumeOverlap.Contains(volume, runner.PlayerCollider);
    }

    private void OnSpent(Hazard h)
    {
        if (playerWasNear && runner != null && runner.IsLegRunning && !runner.Player.IsDead)
            runner.Clock.AwardCloseCall();
        playerWasNear = false;
    }

    private void OnDrawGizmos()
    {
        VolumeOverlap.DrawGizmo(GetComponent<Collider>(), new Color(1f, 0.5f, 0f));
    }
}
