using System;
using UnityEngine;

/// <summary>
/// The Blackridge escape, crudely: three beats gated by GameState flags, a win at the gate, and one objective
/// line on screen.
///   1. Leave the cell house    -> left_cell_house      (player outside the cell-house volume, or below its floor)
///   2. Get the transfer papers  -> has_transfer_papers  (the papers document is held in the player's Papers)
///   3. Reach the gate with them -> escaped              (player inside the gate volume while holding the papers)
/// Escaping stops the run: input off, time stopped, an "Escaped" screen. Getting caught is handled by
/// CatchConsequence (back to the cell or checkpoint); completed beats stay completed.
/// Volumes are trigger BoxColliders on the Ignore Raycast layer; the player's position is tested against them
/// each frame rather than through trigger messages, so respawn teleports can't miss or double-fire.
/// </summary>
public class EscapeObjectives : MonoBehaviour
{
    public enum Beat { LeaveCellHouse, GetPapers, ReachGate, Escaped }

    [SerializeField] private BoxCollider cellHouseVolume;
    [SerializeField] private BoxCollider gateVolume;
    [SerializeField] private Document transferPapers;

    [Header("Objective text")]
    [SerializeField] private string leaveCellHouseText = "Get out of the cell house without being caught";
    [SerializeField] private string getPapersText = "Find the transfer papers in the Records Annex";
    [SerializeField] private string reachGateText = "Take the transfer papers to the sally port gate";
    [SerializeField] private string needPapersText = "You need the transfer papers";
    [SerializeField] private string escapedTitle = "ESCAPED";
    [SerializeField] private string escapedSubtitle = "The transfer van takes you out of Blackridge.";

    public static EscapeObjectives Instance { get; private set; }
    /// <summary>Raised when the current beat advances.</summary>
    public static event Action<Beat> BeatChanged;

    public Beat Current { get; private set; }
    public string ObjectiveText => Current switch
    {
        Beat.LeaveCellHouse => leaveCellHouseText,
        Beat.GetPapers => getPapersText,
        Beat.ReachGate => reachGateText,
        _ => escapedTitle,
    };

    private PlayerController player;
    private float hintUntil = -1f;
    private float pausedTimeScale = -1f;
    private GUIStyle lineStyle, titleStyle, subStyle;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (pausedTimeScale >= 0f) Time.timeScale = pausedTimeScale;   // never leave the game frozen
    }

    private void Start() => Current = Evaluate();

    private void Update()
    {
        // The objective line is a development aid: off by default, F2 in the Editor and development builds.
        if (DebugOverlays.TogglesAllowed && Input.GetKeyDown(KeyCode.F2)) DebugOverlays.ObjectiveLine = !DebugOverlays.ObjectiveLine;
        if (GameState.Instance == null) return;
        if (player == null) player = FindAnyObjectByType<PlayerController>();

        if (player != null && !player.IsDead && !GameState.Get(Flags.Escaped))
        {
            Vector3 body = player.transform.position + Vector3.up * 0.9f;
            if (!GameState.Get(Flags.LeftCellHouse) && cellHouseVolume != null && !cellHouseVolume.bounds.Contains(body)
                && !(CatchConsequence.Instance != null && CatchConsequence.Instance.IsRespawning))
                GameState.Set(Flags.LeftCellHouse, true);

            if (!GameState.Get(Flags.HasTransferPapers) && HoldsPapers())
                GameState.Set(Flags.HasTransferPapers, true);

            if (gateVolume != null && gateVolume.bounds.Contains(body))
            {
                if (GameState.Get(Flags.HasTransferPapers)) Escape();
                else hintUntil = Time.unscaledTime + 2.5f;
            }
        }

        var now = Evaluate();
        if (now != Current)
        {
            Current = now;
            Debug.Log($"[Escape] Beat: {Current} - {ObjectiveText}");
            BeatChanged?.Invoke(Current);
        }
    }

    private static Beat Evaluate()
    {
        if (GameState.Instance == null) return Beat.LeaveCellHouse;
        if (GameState.Get(Flags.Escaped)) return Beat.Escaped;
        if (!GameState.Get(Flags.LeftCellHouse)) return Beat.LeaveCellHouse;
        if (!GameState.Get(Flags.HasTransferPapers)) return Beat.GetPapers;
        return Beat.ReachGate;
    }

    private bool HoldsPapers()
    {
        if (transferPapers == null) return false;
        foreach (var r in GameState.Instance.Documents)
            if (r.documentId == transferPapers.Id) return r.held;
        return false;
    }

    private void Escape()
    {
        GameState.Set(Flags.Escaped, true);
        player.InputEnabled = false;
        pausedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Debug.Log("[Escape] Escaped through the gate with the transfer papers.");
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -15;   // over the stealth feedback, under the catch fade
        float scale = Screen.height / 1080f;
        if (lineStyle == null)
        {
            lineStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            titleStyle = new GUIStyle(lineStyle) { alignment = TextAnchor.MiddleCenter };
            subStyle = new GUIStyle(lineStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal };
        }

        if (Current == Beat.Escaped)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            titleStyle.fontSize = Mathf.RoundToInt(72 * scale);
            subStyle.fontSize = Mathf.RoundToInt(26 * scale);
            Shadowed(new Rect(0, Screen.height * 0.42f - 50 * scale, Screen.width, 100 * scale), escapedTitle, titleStyle, scale);
            Shadowed(new Rect(0, Screen.height * 0.42f + 50 * scale, Screen.width, 40 * scale), escapedSubtitle, subStyle, scale);
            return;
        }

        lineStyle.fontSize = Mathf.RoundToInt(24 * scale);
        if (DebugOverlays.ObjectiveLine) Shadowed(new Rect(0, 24 * scale, Screen.width, 40 * scale), ObjectiveText, lineStyle, scale);
        if (Time.unscaledTime < hintUntil)
            Shadowed(new Rect(0, 60 * scale, Screen.width, 40 * scale), needPapersText, lineStyle, scale, new Color(1f, 0.8f, 0.35f, 0.95f));
    }

    private static void Shadowed(Rect r, string text, GUIStyle style, float scale, Color? colour = null)
    {
        style.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
        GUI.Label(new Rect(r.x + 2 * scale, r.y + 2 * scale, r.width, r.height), text, style);
        style.normal.textColor = colour ?? new Color(1f, 1f, 1f, 0.92f);
        GUI.Label(r, text, style);
    }
}
