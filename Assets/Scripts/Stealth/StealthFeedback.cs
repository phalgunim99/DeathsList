using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tells the player they are being noticed before they are caught.
/// - Directional indicator: an arc around the screen centre pointing toward each guard that is noticing
///   the player, filling from the middle outward as that guard's awareness rises (amber, then red; pulses
///   while the guard investigates).
/// - Audio: a soft cue when a guard first becomes suspicious, a distinct one when they commit to
///   investigating, cues for hidden/exposed transitions and the catch.
/// - Hidden state: a violet edge vignette while hidden; leaving cover flashes the edges and plays a cue.
/// Cues are synthesised at start-up when no clip is assigned, so it works before real audio exists.
/// </summary>
public class StealthFeedback : MonoBehaviour
{
    [Header("Direction indicator")]
    [Tooltip("Distance of the arcs from the screen centre, as a fraction of screen height.")]
    [SerializeField] private float radius = 0.2f;
    [Tooltip("Arc width relative to the radius.")]
    [SerializeField] private float arcScale = 1f;
    [Tooltip("Guards below this awareness show no indicator (unless they can see the player).")]
    [SerializeField] private float showAbove = 0.02f;
    [SerializeField] private Color suspiciousColour = new Color(1f, 0.78f, 0.25f, 0.95f);
    [SerializeField] private Color investigatingColour = new Color(1f, 0.32f, 0.15f, 1f);
    [Tooltip("Opacity of the unfilled part of an arc.")]
    [SerializeField] private float trackOpacity = 0.22f;
    [SerializeField] private float pulseSpeed = 6f;

    [Header("Hidden / exposed")]
    [SerializeField] private Color hiddenVignette = new Color(0.28f, 0.12f, 0.5f, 0.55f);
    [SerializeField] private Color exposedFlash = new Color(1f, 0.95f, 0.8f, 0.6f);
    [SerializeField] private float exposedFlashSeconds = 0.4f;
    [SerializeField] private float vignetteFadeSpeed = 6f;

    [Header("Audio (synthesised when empty)")]
    [SerializeField] private AudioClip suspiciousCue;
    [SerializeField] private AudioClip investigatingCue;
    [SerializeField] private AudioClip exposedCue;
    [SerializeField] private AudioClip hiddenCue;
    [SerializeField] private AudioClip caughtCue;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.7f;
    [Tooltip("Awareness at which a guard counts as suspicious for the first cue.")]
    [SerializeField] private float suspicionThreshold = 0.08f;
    [Tooltip("Minimum seconds between two suspicion cues.")]
    [SerializeField] private float cueCooldown = 0.35f;

    private class Track { public bool suspicious; public GuardPerception.State state; }

    private readonly Dictionary<GuardPerception, Track> tracks = new Dictionary<GuardPerception, Track>();
    private AudioSource source;
    private Texture2D arc, vignette;
    private bool wasHidden;
    private float hiddenAmount;
    private float flash;
    private float lastSuspicionCue = -10f;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        if (suspiciousCue == null) suspiciousCue = CueSynth.Notes("Suspicious", new[] { 523f, 659f }, 0.11f, CueSynth.Wave.Sine, 0.35f);
        if (investigatingCue == null) investigatingCue = CueSynth.Notes("Investigating", new[] { 880f, 740f, 587f }, 0.09f, CueSynth.Wave.Triangle, 0.55f);
        if (exposedCue == null) exposedCue = CueSynth.Sweep("Exposed", 300f, 1100f, 0.22f, 0.5f);
        if (hiddenCue == null) hiddenCue = CueSynth.Sweep("Hidden", 420f, 180f, 0.3f, 0.3f);
        if (caughtCue == null) caughtCue = CueSynth.Chord("Caught", new[] { 311f, 330f, 466f }, 0.8f, 0.6f);
        arc = MakeArc();
        vignette = MakeVignette();
        wasHidden = PlayerStealth.Active != null && PlayerStealth.Active.IsHidden;
    }

    private void OnEnable() => StealthDirector.PlayerCaught += OnCaught;
    private void OnDisable() => StealthDirector.PlayerCaught -= OnCaught;
    private void OnCaught(GuardPerception guard, Vector3 at) => source.PlayOneShot(caughtCue, volume);

    private void Update()
    {
        var player = PlayerStealth.Active;
        if (player == null) return;

        // Hidden <-> visible: distinct visual and audio change at the moment it happens.
        if (player.IsHidden != wasHidden)
        {
            if (player.IsHidden) source.PlayOneShot(hiddenCue, volume * 0.8f);
            else { source.PlayOneShot(exposedCue, volume); flash = 1f; }
            wasHidden = player.IsHidden;
        }
        hiddenAmount = Mathf.MoveTowards(hiddenAmount, player.IsHidden ? 1f : 0f, vignetteFadeSpeed * Time.unscaledDeltaTime);
        flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime / Mathf.Max(0.01f, exposedFlashSeconds));

        foreach (var g in GuardPerception.All)
        {
            if (!tracks.TryGetValue(g, out var tr)) tracks[g] = tr = new Track { state = g.CurrentState };
            if (!tr.suspicious && g.Awareness >= suspicionThreshold)
            {
                tr.suspicious = true;
                if (Time.unscaledTime - lastSuspicionCue > cueCooldown && g.CurrentState == GuardPerception.State.Patrol)
                {
                    source.PlayOneShot(suspiciousCue, volume);
                    lastSuspicionCue = Time.unscaledTime;
                }
            }
            else if (tr.suspicious && g.Awareness < suspicionThreshold * 0.5f) tr.suspicious = false;

            if (g.CurrentState == GuardPerception.State.Investigating && tr.state != GuardPerception.State.Investigating)
                source.PlayOneShot(investigatingCue, volume);
            tr.state = g.CurrentState;
        }
    }

    private void OnGUI()
    {
        GUI.depth = -8;   // stays visible over an open document: the world doesn't stop while reading
        if (Event.current.type != EventType.Repaint) return;
        var player = PlayerStealth.Active;
        var cam = Camera.main;
        if (player == null || cam == null) return;

        var full = new Rect(0, 0, Screen.width, Screen.height);
        if (hiddenAmount > 0.001f)
        {
            GUI.color = new Color(hiddenVignette.r, hiddenVignette.g, hiddenVignette.b, hiddenVignette.a * hiddenAmount);
            GUI.DrawTexture(full, vignette);
        }
        if (flash > 0.001f)
        {
            GUI.color = new Color(exposedFlash.r, exposedFlash.g, exposedFlash.b, exposedFlash.a * flash);
            GUI.DrawTexture(full, vignette);
        }

        // One arc per noticing guard, rotated toward them relative to where the camera faces.
        Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        float rs = Screen.height * radius;
        float s = rs / ArcOuter;
        float w = ArcW * s * arcScale, h = ArcH * s;
        Vector3 camForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        foreach (var g in GuardPerception.All)
        {
            if (g.Awareness < showAbove && !g.CanSeePlayer) continue;
            Vector3 to = Vector3.ProjectOnPlane(g.transform.position - player.transform.position, Vector3.up);
            float angle = Vector3.SignedAngle(camForward, to, Vector3.up);
            bool investigating = g.CurrentState == GuardPerception.State.Investigating || g.CurrentState == GuardPerception.State.Caught;
            Color c = investigating ? investigatingColour : Color.Lerp(suspiciousColour, investigatingColour, g.Awareness);
            float pulse = investigating ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * pulseSpeed) : 1f;
            float fill = Mathf.Clamp01(g.Awareness);

            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, centre);
            var rect = new Rect(centre.x - w * 0.5f, centre.y - (ArcInnerCentre + ArcH) * s, w, h);
            GUI.color = new Color(c.r, c.g, c.b, c.a * trackOpacity);
            GUI.DrawTexture(rect, arc);
            if (fill > 0f)
            {
                GUI.color = new Color(c.r, c.g, c.b, c.a * pulse);
                var sub = new Rect(rect.x + rect.width * (0.5f - fill * 0.5f), rect.y, rect.width * fill, rect.height);
                GUI.DrawTextureWithTexCoords(sub, arc, new Rect(0.5f - fill * 0.5f, 0f, fill, 1f));
            }
            GUI.matrix = m;
        }
        GUI.color = Color.white;
    }

    // An arc band spanning 40 degrees of a circle whose centre lies below the texture.
    private const int ArcW = 256, ArcH = 40;
    private const float ArcOuter = 374f, ArcInner = 348f, ArcInnerCentre = 336f;

    private static Texture2D MakeArc()
    {
        var t = new Texture2D(ArcW, ArcH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[ArcW * ArcH];
        for (int y = 0; y < ArcH; y++)
            for (int x = 0; x < ArcW; x++)
            {
                float dx = x + 0.5f - ArcW * 0.5f, dy = y + 0.5f + ArcInnerCentre;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Abs(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg);
                float band = Mathf.Clamp01((r - ArcInner) / 2f) * Mathf.Clamp01((ArcOuter - r) / 2f);
                float ends = Mathf.Clamp01((20f - ang) / 2.5f);
                px[y * ArcW + x] = new Color(1, 1, 1, band * ends);
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    private static Texture2D MakeVignette()
    {
        const int n = 128;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v) / 1.414f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                px[y * n + x] = new Color(1, 1, 1, a);
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }
}

/// <summary>Tiny synthesiser for placeholder UI cues.</summary>
public static class CueSynth
{
    public enum Wave { Sine, Triangle }
    private const int Rate = 44100;

    public static AudioClip Notes(string name, float[] freqs, float noteSeconds, Wave wave, float gain)
    {
        int per = (int)(Rate * noteSeconds);
        var data = new float[per * freqs.Length];
        for (int n = 0; n < freqs.Length; n++)
            for (int i = 0; i < per; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, i / (Rate * 0.005f)) * Mathf.Exp(-t * 18f);
                float ph = t * freqs[n];
                float s = wave == Wave.Sine ? Mathf.Sin(ph * Mathf.PI * 2f) : 1f - 4f * Mathf.Abs(Mathf.Repeat(ph + 0.25f, 1f) - 0.5f);
                data[n * per + i] = s * env * gain;
            }
        return Make(name, data);
    }

    public static AudioClip Sweep(string name, float from, float to, float seconds, float gain)
    {
        int count = (int)(Rate * seconds);
        var data = new float[count];
        float phase = 0f;
        for (int i = 0; i < count; i++)
        {
            float k = i / (float)count;
            phase += Mathf.Lerp(from, to, k) / Rate;
            float env = Mathf.Min(1f, i / (Rate * 0.01f)) * (1f - k) * (1f - k);
            data[i] = Mathf.Sin(phase * Mathf.PI * 2f) * env * gain;
        }
        return Make(name, data);
    }

    public static AudioClip Chord(string name, float[] freqs, float seconds, float gain)
    {
        int count = (int)(Rate * seconds);
        var data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Min(1f, i / (Rate * 0.004f)) * Mathf.Exp(-t * 4f);
            float s = 0f;
            foreach (float f in freqs) s += Mathf.Sin(t * f * Mathf.PI * 2f);
            data[i] = s / freqs.Length * env * gain;
        }
        return Make(name, data);
    }

    private static AudioClip Make(string name, float[] data)
    {
        var clip = AudioClip.Create("Cue_" + name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
