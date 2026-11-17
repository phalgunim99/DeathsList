using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Owns the catch. The first guard to reach full awareness reports here; the director fires a single
/// Caught event (C# and UnityEvent, for the checkpoint/restart system to hook later), alerts nearby
/// guards if enabled, then locks player input and freezes guards briefly so the catch reads clearly.
/// No consequence is implemented here: when the freeze ends, play resumes and CatchSequenceFinished fires.
/// The consequence (fade, respawn, guard reset) lives in CatchConsequence, which hooks both events.
/// </summary>
public class StealthDirector : MonoBehaviour
{
    [SerializeField] private StealthTuning tuning;
    [Tooltip("Fired once per catch with the player's position. Hook the checkpoint/restart system here.")]
    [SerializeField] private UnityEvent<Vector3> onCaught = new UnityEvent<Vector3>();

    public static StealthDirector Instance { get; private set; }
    /// <summary>True while guards are frozen after a catch.</summary>
    public static bool GuardsFrozen { get; private set; }
    /// <summary>Fired once per catch: the catching guard and where the player was.</summary>
    public static event Action<GuardPerception, Vector3> PlayerCaught;
    /// <summary>Fired once when a catch's freeze ends, after input is handed back and the catcher is released.</summary>
    public static event Action CatchSequenceFinished;

    public bool CatchInProgress { get; private set; }
    public GuardPerception Catcher { get; private set; }
    public int CatchCount { get; private set; }
    public int LastAlertCount { get; private set; }

    private float freezeUntil;
    private bool restoreInput;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) { Instance = null; GuardsFrozen = false; }
    }

    /// <summary>Called by a guard whose awareness reached the caught threshold. Ignored during a catch.</summary>
    public void ReportFullAwareness(GuardPerception guard)
    {
        if (CatchInProgress || tuning == null) return;
        CatchInProgress = true;
        Catcher = guard;
        CatchCount++;
        guard.EnterCaught();

        var player = PlayerStealth.Active;
        Vector3 at = player != null ? player.transform.position : guard.LastKnownPosition;
        PlayerCaught?.Invoke(guard, at);
        onCaught?.Invoke(at);

        LastAlertCount = 0;
        if (tuning.alertEnabled)
            foreach (var other in GuardPerception.All)
            {
                if (other == guard) continue;
                if (Vector3.Distance(other.transform.position, guard.transform.position) > tuning.alertRadius) continue;
                if (other.ReceiveAlert(guard.LastKnownPosition, tuning.alertAwareness)) LastAlertCount++;
            }

        var controller = player != null ? player.GetComponent<PlayerController>() : null;
        restoreInput = controller != null && controller.InputEnabled;
        if (controller != null) controller.InputEnabled = false;
        GuardsFrozen = true;
        freezeUntil = Time.unscaledTime + tuning.caughtFreezeSeconds;
    }

    private void Update()
    {
        if (!CatchInProgress || Time.unscaledTime < freezeUntil) return;
        GuardsFrozen = false;
        var player = PlayerStealth.Active;
        if (restoreInput && player != null) player.GetComponent<PlayerController>().InputEnabled = true;
        if (Catcher != null) Catcher.EndCaught();
        CatchInProgress = false;
        CatchSequenceFinished?.Invoke();
    }
}
