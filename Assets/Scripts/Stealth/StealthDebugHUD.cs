using UnityEngine;

/// <summary>
/// On-screen detection readout for tuning: hidden or not, guards currently seeing the player,
/// highest awareness (and which guard), current noise radius, plus gait, light and surface.
/// Off by default; F1 in the Editor and development builds (see DebugOverlays).
/// </summary>
public class StealthDebugHUD : MonoBehaviour
{
    [Tooltip("F1 shows it in the Editor and development builds; it is always off to begin with (DebugOverlays).")]
    [SerializeField] private KeyCode toggleKey = KeyCode.F1;
    [SerializeField] private Vector2 position = new Vector2(16, 16);
    [SerializeField] private float width = 380f;
    [SerializeField] private int fontSize = 15;
    [SerializeField] private Color background = new Color(0f, 0f, 0f, 0.6f);

    private GUIStyle style;
    private Texture2D bg;

    private float windowStart;
    private int checksPerSecond;

    /// <summary>Line-of-sight raycasts per second across all guards, for the performance check.</summary>
    public int ChecksPerSecond => checksPerSecond;

    private void Update()
    {
        if (DebugOverlays.TogglesAllowed && Input.GetKeyDown(toggleKey)) DebugOverlays.StealthReadout = !DebugOverlays.StealthReadout;
        if (Time.unscaledTime - windowStart >= 1f)
        {
            checksPerSecond = GuardPerception.LineOfSightChecks;
            GuardPerception.LineOfSightChecks = 0;
            windowStart = Time.unscaledTime;
        }
    }

    private void OnGUI()
    {
        if (!DebugOverlays.StealthReadout) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = fontSize, richText = true };
            bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, background);
            bg.Apply();
        }
        var player = PlayerStealth.Active;
        int seeing = 0;
        float highest = 0f;
        GuardPerception top = null;
        bool caught = false;
        foreach (var g in GuardPerception.All)
        {
            if (g.CanSeePlayer) seeing++;
            if (g.Awareness > highest) { highest = g.Awareness; top = g; }
            if (g.CurrentState == GuardPerception.State.Caught) caught = true;
        }
        float investigate = top != null && top.Tuning != null ? top.Tuning.investigateThreshold : 0.5f;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<b>DETECTION</b>  <size=11>(F1)</size>");
        if (player == null) sb.AppendLine("No player with PlayerStealth in the scene.");
        else
        {
            sb.AppendLine(player.IsHidden ? $"Hidden: <color=#b48cff><b>YES</b></color>  ({player.CurrentZone.name.Replace("DarkPocket_", "")})" : "Hidden: <b>no</b>");
            sb.AppendLine($"Guards seeing you: <b>{(seeing > 0 ? $"<color=#ff5040>{seeing}</color>" : "0")}</b>");
            string hex = ColorUtility.ToHtmlStringRGB(GuardPerception.AwarenessColour(highest, investigate));
            sb.AppendLine($"Highest awareness: <color=#{hex}><b>{highest:0.00}</b></color>{(top != null && highest > 0f ? $"  {top.name} ({top.CurrentState})" : "")}");
            string surface = player.Surface != null ? $" on {player.Surface.label}" : "";
            sb.AppendLine($"Noise radius: <b>{player.NoiseRadius:0.0} m</b>  ({player.CurrentGait}{surface})");
            sb.AppendLine($"Profile: {player.Profile:0.00}  ({(player.IsCrouching ? "crouched" : "standing")}, {(player.InLight ? "in light" : "dim")}, exposure {player.LightExposure:0.00})");
            if (top != null && top.CanSeePlayer) sb.AppendLine($"Best sight: visibility {top.Visibility:0.00}, focal {top.FocalWeight:0.00}, {top.SightDistance:0.0} m");
            int alerted = 0;
            foreach (var g in GuardPerception.All) if (g.Alerted) alerted++;
            var director = StealthDirector.Instance;
            sb.AppendLine($"<size=12>LOS raycasts/s: {checksPerSecond}   alerted: {alerted}   catches: {(director != null ? director.CatchCount : 0)}</size>");
            if (caught || StealthDirector.GuardsFrozen) sb.AppendLine("<color=#ff3020><b>CAUGHT</b></color>" + (StealthDirector.GuardsFrozen ? "  (input locked, guards frozen)" : ""));
        }

        var content = new GUIContent(sb.ToString());
        float h = style.CalcHeight(content, width - 20);
        var rect = new Rect(position.x, position.y, width, h + 16);
        GUI.DrawTexture(rect, bg);
        GUI.Label(new Rect(rect.x + 10, rect.y + 8, width - 20, h), content, style);
    }
}
