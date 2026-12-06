using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Plays comic panels full screen, one at a time: each fades in from black over <see cref="fadeIn"/>, drifts in a
/// slow push (up to <see cref="push"/>, easing out so it never stops dead), and holds until the player clicks or
/// presses Space, then cuts to the next. Esc skips the rest. The panel sits in a 16:9 frame, letterboxed on black
/// and masked, so the push never spills into the bars.
///
/// One panel can be interactive: clicking the hotspot on <see cref="hotspotPanel"/> shows <see cref="hotspotShows"/>,
/// and the next click or Space returns to it. Every visit adds 1 to the <see cref="hotspotCounter"/> flag, silently.
///
/// Two uses: in the PrologueComic scene it plays on its own (<see cref="playOnStart"/>) and asks GameFlow to move on
/// when it ends; GameFlow also builds one at runtime (<see cref="Create"/>) for the panels after the arrest, and
/// waits on <see cref="Play"/>.
///
/// Text comes from <see cref="script"/> (prologue_panels.json), matched to panels by image name; nothing is written
/// here. A panel's lines show one at a time, each fading in, advanced by the same click or Space as the panels; the
/// panel moves on after its last line. Captions (the official record) sit top left in a hard-edged box, uppercase and
/// spaced; dialogue (people talking) sits bottom centre on a soft scrim, the speaker's name above it ("ELENA (off)"
/// when off-frame). Both stay inside a safe margin of the 16:9 frame and do not push with the picture. The hotspot's
/// panel shows its cyclingLines entry for the Nth visit (from the counter flag); a missing or null entry shows
/// nothing. holdExtraSeconds holds a panel that much longer before input counts.
/// </summary>
public class ComicPlayer : MonoBehaviour
{
    [Tooltip("The panels, in play order. The hotspot's panel is only reached through the hotspot, so it is not listed.")]
    [SerializeField] private Sprite[] panels = new Sprite[0];
    [SerializeField] private float fadeIn = 0.5f;
    [Tooltip("How far each panel pushes in: 0.02 is 2%.")]
    [SerializeField] private float push = 0.02f;
    [Tooltip("Seconds for the push to cover about two thirds of its distance. It keeps easing in after that.")]
    [SerializeField] private float pushTime = 8f;
    [Tooltip("The frame's shape. The panels fill it (cropping the slightest sliver if their own shape differs).")]
    [SerializeField] private float frameAspect = 16f / 9f;

    [Header("Interactive panel")]
    [SerializeField] private Sprite hotspotPanel;
    [Tooltip("The clickable area, in the panel's 0-1 space (origin bottom left).")]
    [SerializeField] private Rect hotspot;
    [SerializeField] private Sprite hotspotShows;
    [Tooltip("Counter flag id (Flags) that each hotspot click adds 1 to. Never shown.")]
    [SerializeField] private string hotspotCounter = "";

    [Header("Text")]
    [Tooltip("prologue_panels.json: every line, per panel, by image name.")]
    [SerializeField] private TextAsset script;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private float lineFade = 0.35f;
    [Tooltip("Margin kept clear inside the 16:9 frame, as a fraction of its width (x) and height (y).")]
    [SerializeField] private Vector2 safeMargin = new Vector2(0.07f, 0.08f);

    [Header("Scene use")]
    [Tooltip("Play on Start and ask GameFlow to advance at the end (the PrologueComic scene). Off when GameFlow drives it.")]
    [SerializeField] private bool playOnStart = true;

    private RectTransform frame, image;
    private Image picture;
    private bool skipped;

    /// <summary>True while the player is showing panels.</summary>
    public bool Playing { get; private set; }
    /// <summary>A panel has started to come up (its fade-in begins). GameFlow times the coda's sound from it.</summary>
    public event Action<Sprite> PanelShown;

    /// <summary>A player for GameFlow to drive (no hotspot, no auto-play), on its own canvas over everything.</summary>
    public static ComicPlayer Create(Sprite[] sequence, TextAsset script, TMP_FontAsset font)
    {
        var go = new GameObject("ComicPlayer");
        go.SetActive(false);
        var player = go.AddComponent<ComicPlayer>();
        player.panels = sequence;
        player.script = script;
        player.font = font;
        player.playOnStart = false;
        go.SetActive(true);
        return player;
    }

    private void Awake()
    {
        Build();
        LoadScript();
    }

    private IEnumerator Start()
    {
        if (!playOnStart) yield break;
        // The flow is still finishing the load under its black; then this canvas is the black.
        while (GameFlow.Instance != null && GameFlow.Instance.Busy) yield return null;
        if (GameFlow.Instance != null) { GameFlow.Instance.SceneOwnsEscape = true; GameFlow.Instance.Uncover(); }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return Play();
        if (GameFlow.Instance != null) GameFlow.Instance.Advance();
    }

    private void OnDisable()
    {
        if (playOnStart && GameFlow.Instance != null) GameFlow.Instance.SceneOwnsEscape = false;
    }

    /// <summary>Shows every panel in turn. Ends after the last one is dismissed, or at once on Esc.</summary>
    public IEnumerator Play()
    {
        Playing = true;
        skipped = false;
        for (int i = 0; i < panels.Length && !skipped; i++)
        {
            var panel = panels[i];
            if (panel == null) continue;
            var entry = Entry(panel);
            var lines = Spoken(entry?.lines);
            while (!skipped)
            {
                HideLine();
                yield return Show(panel);
                if (skipped) break;
                bool hotspotHit = false;
                if (lines.Count == 0)
                {
                    yield return HoldExtra(entry);
                    if (!skipped) yield return WaitForInput(panel, hit => hotspotHit = hit);
                }
                else
                {
                    // One line at a time; the input that would move the panel on shows the next line instead.
                    for (int l = 0; l < lines.Count && !skipped && !hotspotHit; l++)
                    {
                        yield return ShowLine(lines[l]);
                        if (l == 0) yield return HoldExtra(entry);
                        if (!skipped) yield return WaitForInput(panel, hit => hotspotHit = hit);
                    }
                }
                HideLine();
                if (skipped || !hotspotHit) break;
                // The aside, then back to the same panel for another look (or to move on).
                Count();
                yield return Show(hotspotShows);
                var aside = CyclingLine(Entry(hotspotShows));
                if (aside != null && !skipped) yield return ShowLine(aside);
                if (!skipped) yield return WaitForInput(hotspotShows, null);
            }
        }
        HideLine();
        Playing = false;
    }

    /// <summary>The panel's holdExtraSeconds: input does not count until it has passed. Esc still skips.</summary>
    private IEnumerator HoldExtra(PanelEntry entry)
    {
        if (entry == null || entry.holdExtraSeconds <= 0f) yield break;
        float until = Time.unscaledTime + entry.holdExtraSeconds;
        while (Time.unscaledTime < until && !EscPressed()) yield return null;
    }

    // ---------------------------------------------------------------- panels

    /// <summary>Cuts to the panel and fades it in from black, the push starting with it. Esc ends it early.</summary>
    private IEnumerator Show(Sprite sprite)
    {
        picture.sprite = sprite;
        var fit = image.GetComponent<AspectRatioFitter>();
        fit.aspectRatio = sprite.rect.width / sprite.rect.height;
        float start = Time.unscaledTime;
        SetAlpha(0f);
        image.localScale = Vector3.one;
        PanelShown?.Invoke(sprite);
        StopCoroutine(nameof(Drift));
        StartCoroutine(nameof(Drift));
        while (Time.unscaledTime - start < fadeIn)
        {
            if (EscPressed()) yield break;
            float k = (Time.unscaledTime - start) / fadeIn;
            SetAlpha(k * k * (3f - 2f * k));
            yield return null;
        }
        SetAlpha(1f);
    }

    private IEnumerator Drift()
    {
        float start = Time.unscaledTime;
        while (true)
        {
            float k = 1f - Mathf.Exp(-(Time.unscaledTime - start) / Mathf.Max(0.01f, pushTime));
            image.localScale = Vector3.one * (1f + push * k);
            yield return null;
        }
    }

    /// <summary>Waits for a click or Space (or Esc). Reports whether the click landed on this panel's hotspot.</summary>
    private IEnumerator WaitForInput(Sprite showing, Action<bool> onHotspot)
    {
        // Skip the frame the panel's own fade ended on, so one press never dismisses two panels.
        yield return null;
        while (true)
        {
            if (EscPressed()) yield break;
            if (Input.GetMouseButtonDown(0))
            {
                bool hit = showing == hotspotPanel && hotspotShows != null && OverHotspot(Input.mousePosition);
                onHotspot?.Invoke(hit);
                yield break;
            }
            if (Input.GetKeyDown(KeyCode.Space)) { onHotspot?.Invoke(false); yield break; }
            yield return null;
        }
    }

    /// <summary>Whether a screen point is on the hotspot, in the panel's own space (so the push moves it too).</summary>
    private bool OverHotspot(Vector2 screen)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, screen, null, out var inFrame)) return false;
        if (!frame.rect.Contains(inFrame)) return false;   // in the letterbox, off the picture
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(image, screen, null, out var local)) return false;
        return hotspot.Contains(Rect.PointToNormalized(image.rect, local));
    }

    private bool EscPressed()
    {
        if (!skipped && Input.GetKeyDown(KeyCode.Escape)) skipped = true;
        return skipped;
    }

    private void Count()
    {
        if (Flags.Find(hotspotCounter) is CounterFlag counter) GameState.Add(counter);
    }

    private void SetAlpha(float a) => picture.color = new Color(1f, 1f, 1f, a);

    // ---------------------------------------------------------------- script

    [Serializable] private class ScriptFile { public PanelEntry[] panels; }
    [Serializable] private class PanelEntry { public int n; public string image; public Line[] lines; public Line[] cyclingLines; public float holdExtraSeconds; }
    [Serializable] private class Line { public string who; public string text; public bool off; }

    private const string Caption = "CAPTION";
    private readonly Dictionary<string, PanelEntry> entries = new Dictionary<string, PanelEntry>();

    private void LoadScript()
    {
        entries.Clear();
        if (script == null) return;
        var file = JsonUtility.FromJson<ScriptFile>(script.text);
        if (file?.panels == null) { Debug.LogWarning($"[ComicPlayer] {script.name} has no panels."); return; }
        foreach (var p in file.panels) if (!string.IsNullOrEmpty(p.image)) entries[p.image] = p;
    }

    private PanelEntry Entry(Sprite sprite)
    {
        if (sprite == null || script == null) return null;
        if (entries.TryGetValue(sprite.name, out var e)) return e;
        Debug.LogWarning($"[ComicPlayer] {script.name} has no panel for image '{sprite.name}'.");
        return null;
    }

    /// <summary>A null line in the file reads back as an empty one; either way it says nothing.</summary>
    private static bool Says(Line line) => line != null && !string.IsNullOrEmpty(line.text);

    private static List<Line> Spoken(Line[] lines)
    {
        var list = new List<Line>();
        if (lines != null) foreach (var l in lines) if (Says(l)) list.Add(l);
        return list;
    }

    /// <summary>The hotspot panel's line for this visit: the Nth entry for the Nth click, or none.</summary>
    private Line CyclingLine(PanelEntry entry)
    {
        if (entry?.cyclingLines == null || !(Flags.Find(hotspotCounter) is CounterFlag counter)) return null;
        int n = GameState.Get(counter);
        return n >= 1 && n <= entry.cyclingLines.Length && Says(entry.cyclingLines[n - 1]) ? entry.cyclingLines[n - 1] : null;
    }

    // ---------------------------------------------------------------- lines

    private RecordCaption caption;
    private RectTransform dialogueBox;
    private CanvasGroup dialogueGroup;
    private TextMeshProUGUI speakerText, dialogueText;
    private Image dialogueScrim;
    private Line showing;

    /// <summary>Cuts any line away and fades this one in (a caption or a speaker's line).</summary>
    private IEnumerator ShowLine(Line line)
    {
        HideLine();
        showing = line;
        bool isCaption = line.who == Caption;
        var group = isCaption ? caption.Group : dialogueGroup;
        if (isCaption) caption.Set(line.text);
        else
        {
            speakerText.text = line.off ? $"{line.who} (off)" : line.who;
            dialogueText.text = line.text;
        }
        group.gameObject.SetActive(true);
        Layout();
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < lineFade)
        {
            if (EscPressed()) yield break;
            float k = (Time.unscaledTime - start) / lineFade;
            group.alpha = k * k * (3f - 2f * k);
            yield return null;
        }
        group.alpha = 1f;
    }

    private void HideLine()
    {
        showing = null;
        caption?.Hide();
        if (dialogueGroup != null) { dialogueGroup.alpha = 0f; dialogueGroup.gameObject.SetActive(false); }
    }

    private void LateUpdate() { if (showing != null) Layout(); }

    /// <summary>
    /// Sizes the showing line to the frame: type and padding scale with the frame's height, lines wrap to a share of
    /// its width, and the box is placed inside the safe margin (caption top left, dialogue bottom centre).
    /// </summary>
    private void Layout()
    {
        float w = frame.rect.width, h = frame.rect.height;
        if (w <= 0f || h <= 0f) return;
        float mx = w * safeMargin.x, my = h * safeMargin.y;
        float feather = h * 0.045f;

        if (caption.Visible)
        {
            caption.Layout(h, w * 0.42f);
            caption.Root.anchoredPosition = new Vector2(-w / 2f + mx, h / 2f - my);
        }

        if (dialogueGroup.gameObject.activeSelf)
        {
            speakerText.fontSize = h * 0.023f;
            dialogueText.fontSize = h * 0.035f;
            float maxText = w * 0.6f, gap = h * 0.008f;
            var line = dialogueText.GetPreferredValues(dialogueText.text, maxText, 0f);
            line.x = Mathf.Min(line.x, maxText);
            var label = speakerText.GetPreferredValues(speakerText.text);
            float width = Mathf.Max(line.x, label.x);
            speakerText.rectTransform.sizeDelta = new Vector2(width, label.y);
            dialogueText.rectTransform.sizeDelta = new Vector2(width, line.y);
            speakerText.rectTransform.anchoredPosition = new Vector2(0f, line.y + gap);
            dialogueText.rectTransform.anchoredPosition = Vector2.zero;
            dialogueBox.sizeDelta = new Vector2(width, line.y + gap + label.y);
            dialogueBox.anchoredPosition = new Vector2(0f, -h / 2f + my);
            Feather(dialogueScrim, dialogueBox, feather);
        }
    }

    /// <summary>The soft scrim: the box grown by the feather on every side, its edges fading over that width.</summary>
    private static void Feather(Image scrim, RectTransform box, float feather)
    {
        var rt = scrim.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-feather * 1.6f, -feather);
        rt.offsetMax = new Vector2(feather * 1.6f, feather);
        // The sprite's border is SoftBorder texels; draw it at the feather's width.
        scrim.pixelsPerUnitMultiplier = RecordCaption.SoftBorder / Mathf.Max(1f, feather);
    }

    private TextMeshProUGUI Text(string name, Transform parent, Color colour) => RecordCaption.Text(name, parent, font, colour);

    /// <summary>The two text styles, built hidden over the frame (not the pushed picture, so they stay still).</summary>
    private void BuildText()
    {
        var layer = Child("Text", frame);
        Stretch(layer);

        // Caption: the record's voice (RecordCaption, shared with GameFlow's end cards), top left.
        caption = RecordCaption.Build(layer, font);
        caption.Root.pivot = new Vector2(0f, 1f);

        // Dialogue: people talking. A soft scrim, the speaker's name small and warm, the line larger, sentence case.
        dialogueBox = Child("Dialogue", layer);
        dialogueBox.anchorMin = dialogueBox.anchorMax = new Vector2(0.5f, 0.5f);
        dialogueBox.pivot = new Vector2(0.5f, 0f);
        dialogueGroup = dialogueBox.gameObject.AddComponent<CanvasGroup>();
        dialogueGroup.blocksRaycasts = false;
        dialogueScrim = Child("Scrim", dialogueBox).gameObject.AddComponent<Image>();
        dialogueScrim.sprite = RecordCaption.SoftSprite();
        dialogueScrim.type = Image.Type.Sliced;
        dialogueScrim.color = new Color(0f, 0f, 0f, 0.7f);
        dialogueScrim.raycastTarget = false;
        speakerText = Text("Speaker", dialogueBox, new Color(0.95f, 0.78f, 0.5f));
        speakerText.fontStyle = FontStyles.UpperCase;
        speakerText.characterSpacing = 14f;
        speakerText.alignment = TextAlignmentOptions.Bottom;
        dialogueText = Text("Line", dialogueBox, new Color(0.97f, 0.96f, 0.93f));
        dialogueText.alignment = TextAlignmentOptions.Top;
        foreach (var t in new[] { speakerText.rectTransform, dialogueText.rectTransform })
        {
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0f);
            t.pivot = new Vector2(0.5f, 0f);
        }

        HideLine();
    }

    // ---------------------------------------------------------------- screen

    /// <summary>Black full screen; a 16:9 masked frame fitted inside it; the picture covering the frame.</summary>
    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        var black = Child("Black", transform);
        Stretch(black);
        black.gameObject.AddComponent<Image>().color = Color.black;

        frame = Child("Frame", transform);
        var frameFit = frame.gameObject.AddComponent<AspectRatioFitter>();
        frameFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        frameFit.aspectRatio = frameAspect;
        frame.gameObject.AddComponent<RectMask2D>();

        image = Child("Panel", frame);
        picture = image.gameObject.AddComponent<Image>();
        picture.raycastTarget = false;
        SetAlpha(0f);
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = frameAspect;

        BuildText();
    }

    private static RectTransform Child(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
