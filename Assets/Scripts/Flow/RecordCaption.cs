using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The official record's voice, as a UI element: a hard-edged near-black plate with a pale rule down its left side,
/// the text in small spaced capitals, cool grey, over a soft scrim. The comic's captions use it (ComicPlayer), and so
/// do GameFlow's end cards, so the record looks the same wherever it speaks.
///
/// An optional note under the head is set apart from it: sentence case, italic, unspaced and dimmer (the card's
/// "According to the official record..." under its timestamp).
/// </summary>
public sealed class RecordCaption
{
    public RectTransform Root { get; private set; }
    public CanvasGroup Group { get; private set; }

    private TextMeshProUGUI head, note;
    private Image scrim;
    private RectTransform rule;

    /// <summary>Builds the element under <paramref name="parent"/>, hidden. Pivot and position are the caller's.</summary>
    public static RecordCaption Build(Transform parent, TMP_FontAsset font)
    {
        var c = new RecordCaption();
        c.Root = Child("Caption", parent);
        c.Root.anchorMin = c.Root.anchorMax = new Vector2(0.5f, 0.5f);
        c.Group = c.Root.gameObject.AddComponent<CanvasGroup>();
        c.Group.blocksRaycasts = false;
        c.Group.interactable = false;

        c.scrim = Child("Scrim", c.Root).gameObject.AddComponent<Image>();
        c.scrim.sprite = SoftSprite();
        c.scrim.type = Image.Type.Sliced;
        c.scrim.color = new Color(0f, 0f, 0f, 0.45f);
        c.scrim.raycastTarget = false;

        var plate = Child("Plate", c.Root);
        Stretch(plate);
        var plateImg = plate.gameObject.AddComponent<Image>();
        plateImg.color = new Color(0.035f, 0.04f, 0.05f, 0.86f);
        plateImg.raycastTarget = false;

        c.rule = Child("Rule", c.Root);
        c.rule.anchorMin = new Vector2(0f, 0f);
        c.rule.anchorMax = new Vector2(0f, 1f);
        c.rule.pivot = new Vector2(0f, 0.5f);
        var ruleImg = c.rule.gameObject.AddComponent<Image>();
        ruleImg.color = new Color(0.8f, 0.82f, 0.85f, 0.9f);
        ruleImg.raycastTarget = false;

        c.head = Text("Line", c.Root, font, new Color(0.84f, 0.87f, 0.91f));
        c.head.fontStyle = FontStyles.UpperCase;
        c.head.characterSpacing = 9f;

        c.note = Text("Note", c.Root, font, new Color(0.7f, 0.73f, 0.77f));
        c.note.fontStyle = FontStyles.Italic;
        c.note.characterSpacing = 0f;

        c.Hide();
        return c;
    }

    /// <summary>Sets the text. <paramref name="boldHead"/> sets the head in bold (the end card's timestamp).</summary>
    public void Set(string headText, string noteText = null, bool boldHead = false)
    {
        head.fontStyle = boldHead ? FontStyles.UpperCase | FontStyles.Bold : FontStyles.UpperCase;
        head.text = headText ?? "";
        note.text = noteText ?? "";
        note.gameObject.SetActive(!string.IsNullOrEmpty(noteText));
    }

    public void Show(float alpha)
    {
        Root.gameObject.SetActive(true);
        Group.alpha = alpha;
    }

    public void Hide()
    {
        Group.alpha = 0f;
        Root.gameObject.SetActive(false);
    }

    public bool Visible => Root.gameObject.activeSelf;

    /// <summary>
    /// Sizes the plate for a picture <paramref name="h"/> high: type and padding scale with it (times
    /// <paramref name="scale"/>), and text wraps at <paramref name="maxTextWidth"/>. Returns the plate's size.
    /// </summary>
    public Vector2 Layout(float h, float maxTextWidth, float scale = 1f)
    {
        head.fontSize = h * 0.024f * scale;
        note.fontSize = h * 0.022f * scale;
        float pad = h * 0.02f * scale, ruleW = Mathf.Max(2f, h * 0.003f), gap = h * 0.018f * scale;

        var headSize = Fit(head, maxTextWidth);
        var noteSize = note.gameObject.activeSelf ? Fit(note, maxTextWidth) : Vector2.zero;
        float textW = Mathf.Max(headSize.x, noteSize.x);
        float textH = headSize.y + (noteSize.y > 0f ? gap + noteSize.y : 0f);

        float left = ruleW + pad * 1.2f;
        Place(head.rectTransform, new Vector2(left, -pad), new Vector2(textW, headSize.y));
        if (noteSize.y > 0f) Place(note.rectTransform, new Vector2(left, -pad - headSize.y - gap), new Vector2(textW, noteSize.y));

        var size = new Vector2(textW + ruleW + pad * 2.4f, textH + pad * 2f);
        Root.sizeDelta = size;
        rule.sizeDelta = new Vector2(ruleW, 0f);

        float feather = h * 0.045f * scale * 0.6f;
        var s = scrim.rectTransform;
        s.anchorMin = Vector2.zero;
        s.anchorMax = Vector2.one;
        s.offsetMin = new Vector2(-feather * 1.6f, -feather);
        s.offsetMax = new Vector2(feather * 1.6f, feather);
        scrim.pixelsPerUnitMultiplier = SoftBorder / Mathf.Max(1f, feather);
        return size;
    }

    private static Vector2 Fit(TextMeshProUGUI t, float maxWidth)
    {
        var size = t.GetPreferredValues(t.text, maxWidth, 0f);
        size.x = Mathf.Min(size.x, maxWidth);
        return size;
    }

    private static void Place(RectTransform rt, Vector2 topLeft, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = topLeft;
        rt.sizeDelta = size;
    }

    // ---------------------------------------------------------------- shared pieces

    public const int SoftBorder = 24;
    private static Sprite softSprite;

    /// <summary>A small sliced sprite, opaque in the middle, fading to nothing over its border (the soft scrims).</summary>
    public static Sprite SoftSprite()
    {
        if (softSprite != null) return softSprite;
        int size = SoftBorder * 2 + 4;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y)) / (float)SoftBorder;
                float a = Mathf.Clamp01(edge);
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        softSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(SoftBorder, SoftBorder, SoftBorder, SoftBorder));
        return softSprite;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, Color colour)
    {
        var rt = Child(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.color = colour;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.alignment = TextAlignmentOptions.TopLeft;
        return t;
    }

    public static RectTransform Child(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
