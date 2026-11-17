using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// What being caught costs: once StealthDirector's catch freeze ends, the screen fades to black, the player is
/// put back at the last checkpoint (or the fallback spawn, normally the cell), every guard forgets them and
/// returns to patrol, control comes back and the screen fades in.
///
/// Ownership of input: StealthDirector locks PlayerController.InputEnabled for the freeze and hands it back
/// when the freeze ends, then fires CatchSequenceFinished. This component takes it again in that same call,
/// so the player never gets a frame of control mid-respawn, and returns it with whatever value the director
/// handed back. Under black the player is also killed (guards ignore a dead player, and crouch and velocity
/// are cleared) and revived at the spawn.
///
/// The respawn is in place: the scene is not reloaded and game flags are not rolled back to the checkpoint.
/// </summary>
public class CatchConsequence : MonoBehaviour
{
    [Header("Respawn point")]
    [Tooltip("Where the player goes when there is no usable checkpoint, or always if the toggle below is on.")]
    [SerializeField] private Transform fallbackSpawn;
    [Tooltip("On: always respawn at the fallback spawn. Off: use the last checkpoint when one exists for this scene.")]
    [SerializeField] private bool alwaysRespawnAtFallback;

    [Header("Timing (real seconds, unaffected by time scale)")]
    [Tooltip("Seconds to fade to black, and again to fade back in.")]
    [Min(0f)] [SerializeField] private float fadeDuration = 0.6f;
    [Tooltip("Seconds held on black after the player is moved, before fading back in.")]
    [Min(0f)] [SerializeField] private float respawnDelay = 0.75f;
    [SerializeField] private Color fadeColour = Color.black;

    public static CatchConsequence Instance { get; private set; }

    /// <summary>Catches that led to a respawn, this session. For a HUD.</summary>
    public int CatchCount { get; private set; }
    /// <summary>True from the end of the catch freeze until control is returned.</summary>
    public bool IsRespawning { get; private set; }
    /// <summary>0 = clear, 1 = fully faded.</summary>
    public float FadeAmount { get; private set; }

    /// <summary>Raised when a catch is registered, with the new catch count.</summary>
    public static event Action<int> Caught;
    /// <summary>Raised when the player has been moved and control returned (the fade-in is still running).</summary>
    public static event Action<int> Respawned;

    private bool pending;
    private Coroutine running;
    private PlayerController heldPlayer;
    private bool inputToRestore = true;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        StealthDirector.PlayerCaught += OnPlayerCaught;
        StealthDirector.CatchSequenceFinished += OnCatchSequenceFinished;
    }

    private void OnDisable()
    {
        StealthDirector.PlayerCaught -= OnPlayerCaught;
        StealthDirector.CatchSequenceFinished -= OnCatchSequenceFinished;
        // Never leave the player locked or the screen black if this is switched off mid-respawn.
        if (running != null) StopCoroutine(running);
        running = null;
        if (IsRespawning && heldPlayer != null)
        {
            if (heldPlayer.IsDead) heldPlayer.Revive(heldPlayer.transform.position);
            heldPlayer.InputEnabled = inputToRestore;
        }
        IsRespawning = false;
        pending = false;
        FadeAmount = 0f;
    }

    private void OnPlayerCaught(GuardPerception guard, Vector3 at)
    {
        if (IsRespawning) return;
        pending = true;
        CatchCount++;
        Caught?.Invoke(CatchCount);
    }

    private void OnCatchSequenceFinished()
    {
        if (!pending || IsRespawning) return;
        pending = false;
        var player = PlayerStealth.Active != null ? PlayerStealth.Active.GetComponent<PlayerController>() : FindAnyObjectByType<PlayerController>();
        if (player == null) { Debug.LogWarning("[CatchConsequence] No player to respawn."); return; }

        // StealthDirector has just handed input back; take it again before any frame can use it.
        heldPlayer = player;
        inputToRestore = player.InputEnabled;
        player.InputEnabled = false;
        IsRespawning = true;
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Respawn(player));
    }

    private IEnumerator Respawn(PlayerController player)
    {
        // Fade out. Guards are kept reset so the still-visible player can't be noticed again meanwhile.
        yield return Fade(1f, ResetGuards);

        // Under black: a dead player is invisible to guards and has crouch and velocity cleared.
        player.Kill();
        ResetGuards();
        var (position, yaw, source) = ResolveSpawn(player);
        yield return WaitUnscaled(respawnDelay);

        player.Revive(position);
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var cam = Camera.main != null ? Camera.main.GetComponent<PlayerCamera>() : null;
        if (cam != null) cam.SnapTo(yaw);
        ResetGuards();

        player.InputEnabled = inputToRestore;
        IsRespawning = false;
        heldPlayer = null;
        Debug.Log($"[CatchConsequence] Catch {CatchCount}: respawned at {source} {position}.");
        Respawned?.Invoke(CatchCount);

        yield return Fade(0f, null);
        running = null;
    }

    /// <summary>The checkpoint pose if allowed and saved in this scene, else the fallback spawn, else stay put.</summary>
    private (Vector3 position, float yaw, string source) ResolveSpawn(PlayerController player)
    {
        if (!alwaysRespawnAtFallback && Checkpoint.Exists)
        {
            var data = Checkpoint.Read();
            if (data != null && data.hasPlayerPose && data.scene == SceneManager.GetActiveScene().path)
                return (data.playerPosition, data.playerYaw, "checkpoint");
            Debug.Log("[CatchConsequence] Checkpoint unusable here (other scene, no pose or unreadable); using the fallback spawn.");
        }
        if (fallbackSpawn != null)
            return (fallbackSpawn.position, fallbackSpawn.eulerAngles.y, fallbackSpawn.name);
        Debug.LogWarning("[CatchConsequence] No checkpoint and no fallback spawn assigned; the player stays where they were caught.");
        return (player.transform.position, player.transform.eulerAngles.y, "catch position");
    }

    private static void ResetGuards()
    {
        foreach (var guard in GuardPerception.All) guard.ResetAwareness();
    }

    private IEnumerator Fade(float target, Action eachFrame)
    {
        if (fadeDuration > 0f)
            while (!Mathf.Approximately(FadeAmount, target))
            {
                eachFrame?.Invoke();
                FadeAmount = Mathf.MoveTowards(FadeAmount, target, Time.unscaledDeltaTime / fadeDuration);
                yield return null;
            }
        FadeAmount = target;
        eachFrame?.Invoke();
    }

    private static IEnumerator WaitUnscaled(float seconds)
    {
        float until = Time.unscaledTime + seconds;
        while (Time.unscaledTime < until) yield return null;
    }

    private void OnGUI()
    {
        if (FadeAmount <= 0.001f || Event.current.type != EventType.Repaint) return;
        GUI.depth = -20;   // above StealthFeedback (-8) and the reading UI
        GUI.color = new Color(fadeColour.r, fadeColour.g, fadeColour.b, fadeColour.a * FadeAmount);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}
