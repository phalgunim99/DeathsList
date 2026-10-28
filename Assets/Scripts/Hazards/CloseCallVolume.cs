using UnityEngine;

/// <summary>
/// A larger trigger around a hazard's danger zone. If the player is inside it at the
/// moment the hazard fires, and is still alive when the lethal window ends, they get
/// the clock's close-call bonus.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class CloseCallVolume : MonoBehaviour
{
    [SerializeField] private Hazard hazard;
    [Tooltip("Found once on Awake if left empty.")]
    [SerializeField] private GameRunner runner;

    private BoxCollider box;
    private bool playerWasNear;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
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
                        && VolumeOverlap.Contains(box, runner.PlayerCollider);
    }

    private void OnSpent(Hazard h)
    {
        if (playerWasNear && runner != null && runner.IsLegRunning && !runner.Player.IsDead)
            runner.Clock.AwardCloseCall();
        playerWasNear = false;
    }

    private void OnDrawGizmos()
    {
        VolumeOverlap.DrawGizmo(GetComponent<BoxCollider>(), new Color(1f, 0.5f, 0f));
    }
}
