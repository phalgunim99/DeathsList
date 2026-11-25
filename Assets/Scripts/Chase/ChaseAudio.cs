using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The chase's sound, on the listener. No music.
///   Rain: a bed everywhere, plus a layer for the surface underfoot (tarmac, grass and mud, scaffold steel,
///         a flat roof, the subway), crossfaded as it changes, and muffled under cover.
///   Breathing: Adrian's, worsening across the four minutes and with every sprint, until it is laboured.
///   Hidden with a hunter within 3 m: everything ducks out except his breathing and the hunters' boots.
///   Sirens: at 4:00, distant and closing.
/// Hunters' boots and the dog are 3D sources of their own; the dog registers here to be ducked.
/// </summary>
public class ChaseAudio : MonoBehaviour
{
    public enum Surface { Tarmac, Soft, Metal, Roof, Tunnel }

    [SerializeField] private PlayerController player;
    [SerializeField] private AudioSource rainBed;
    [SerializeField] private AudioSource rainSurfaceA, rainSurfaceB;
    [SerializeField] private AudioSource breathCalm, breathLaboured;
    [SerializeField] private AudioSource sirens;
    [SerializeField] private AudioClip tarmacClip, softClip, metalClip, roofClip, tunnelClip;
    [SerializeField] private float rainBedVolume = 0.55f, rainSurfaceVolume = 0.6f, breathVolume = 0.75f;
    [Tooltip("Hidden and a hunter this close: the world drops away.")]
    [SerializeField] private float duckDistance = 3f;
    [SerializeField] private float chaseSeconds = 240f;

    public static readonly List<AudioSource> Duckable = new List<AudioSource>();
    public Surface Current { get; private set; }
    public bool Ducked { get; private set; }
    /// <summary>0 calm to 1 spent: the clock and the sprinting together.</summary>
    public float Strain { get; private set; }

    private PlayerStealth stealth;
    private AudioLowPassFilter bedFilter, filterA, filterB;
    private bool usingA = true;
    private float exertion, duck = 1f, covered;
    private bool relief, sirensOn;
    private float sirenStart;

    private void Awake()
    {
        stealth = player != null ? player.GetComponent<PlayerStealth>() : null;
        bedFilter = rainBed != null ? rainBed.GetComponent<AudioLowPassFilter>() : null;
        filterA = rainSurfaceA != null ? rainSurfaceA.GetComponent<AudioLowPassFilter>() : null;
        filterB = rainSurfaceB != null ? rainSurfaceB.GetComponent<AudioLowPassFilter>() : null;
    }

    private void Start()
    {
        if (rainSurfaceA != null) { rainSurfaceA.clip = tarmacClip; rainSurfaceA.volume = rainSurfaceVolume; rainSurfaceA.Play(); }
        if (rainSurfaceB != null) { rainSurfaceB.volume = 0f; }
        foreach (var s in new[] { rainBed, breathCalm, breathLaboured })
            if (s != null && !s.isPlaying) s.Play();
    }

    public void StartSirens()
    {
        if (sirens == null || sirensOn) return;
        sirensOn = true;
        sirenStart = Time.time;
        sirens.volume = 0f;
        sirens.Play();
    }

    /// <summary>The end: he has survived. The breathing settles.</summary>
    public void SetRelief(bool on) => relief = on;

    private void Update()
    {
        if (player == null) return;
        float dt = Time.deltaTime;
        var director = ChaseDirector.Instance;
        float clock = director != null ? director.Clock : 0f;

        // Surface underfoot and cover overhead.
        Vector3 p = player.transform.position;
        var surface = Current;
        if (Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var hit, 1.2f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            surface = Classify(hit.collider, p);
        bool under = Physics.Raycast(p + Vector3.up * 1.9f, Vector3.up, 8f, ~((1 << 1) | (1 << 2)), QueryTriggerInteraction.Ignore);
        covered = Mathf.MoveTowards(covered, under ? 1f : 0f, dt * 2f);
        if (surface != Current) Swap(surface);
        Current = surface;

        // Hidden, and a hunter within reach: only breathing and boots.
        bool near = false;
        if (stealth != null && stealth.IsHidden)
            foreach (var h in HunterBrain.All)
                if (Vector3.Distance(h.transform.position, p) < duckDistance) { near = true; break; }
        Ducked = near;
        duck = Mathf.MoveTowards(duck, near ? 0f : 1f, dt * (near ? 3f : 0.8f));

        float cutoff = Mathf.Lerp(22000f, 1400f, covered);
        if (bedFilter != null) bedFilter.cutoffFrequency = cutoff;
        if (rainBed != null) rainBed.volume = rainBedVolume * duck * Mathf.Lerp(1f, 0.55f, covered);
        CrossfadeSurface(dt);
        foreach (var s in Duckable) if (s != null) s.volume = duck;

        // Breathing: clock plus exertion; relief settles it.
        // Exertion is his stamina, spent (PlayerStamina); empty is gasping whatever the clock says.
        var stamina = PlayerStamina.Active;
        if (stamina != null) exertion = stamina.Exhausted ? 1f : 1f - stamina.Stamina;
        else
        {
            if (player.IsSprinting && player.PlanarSpeed > 4f) exertion += dt * 0.12f;
            else exertion -= dt * 0.05f;
            exertion = Mathf.Clamp01(exertion);
        }
        float target = relief ? 0.15f : Mathf.Clamp01(clock / chaseSeconds * 0.55f + exertion * 0.75f);
        Strain = Mathf.MoveTowards(Strain, target, dt * (relief ? 0.05f : 0.25f));
        float b = breathVolume * (near ? 1.25f : 1f);
        if (breathCalm != null) { breathCalm.volume = b * (1f - Strain); breathCalm.pitch = relief ? 0.85f : 1f + 0.15f * Strain; }
        if (breathLaboured != null) { breathLaboured.volume = b * Strain; breathLaboured.pitch = relief ? 0.85f : 0.92f + 0.22f * exertion; }

        if (sirensOn && sirens != null)
        {
            float k = Mathf.Clamp01((Time.time - sirenStart) / 25f);
            sirens.volume = Mathf.Lerp(0.08f, 0.85f, k);
            var f = sirens.GetComponent<AudioLowPassFilter>();
            if (f != null) f.cutoffFrequency = Mathf.Lerp(700f, 9000f, k * k);
        }
    }

    private Surface Classify(Collider c, Vector3 p)
    {
        if (p.y < -1.5f) return Surface.Tunnel;
        var r = c.GetComponent<Renderer>();
        string m = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : c.name;
        if (m.Contains("Lawn") || m.Contains("Mud") || m.Contains("Ballast") || m.Contains("Grass")) return Surface.Soft;
        if (m.Contains("Scaffold") || m.Contains("Galv") || m.Contains("Steel") || m.Contains("Rail") || m.Contains("Skip")) return Surface.Metal;
        if (m.Contains("Fascia") || m.Contains("Slate")) return Surface.Roof;
        return Surface.Tarmac;
    }

    private AudioClip ClipFor(Surface s) => s switch
    {
        Surface.Soft => softClip,
        Surface.Metal => metalClip,
        Surface.Roof => roofClip,
        Surface.Tunnel => tunnelClip,
        _ => tarmacClip,
    };

    private void Swap(Surface s)
    {
        var next = usingA ? rainSurfaceB : rainSurfaceA;
        if (next == null) return;
        next.clip = ClipFor(s);
        next.volume = 0f;
        next.Play();
        usingA = !usingA;
    }

    private void CrossfadeSurface(float dt)
    {
        var on = usingA ? rainSurfaceA : rainSurfaceB;
        var off = usingA ? rainSurfaceB : rainSurfaceA;
        float target = rainSurfaceVolume * duck * (Current == Surface.Tunnel ? 0.7f : Mathf.Lerp(1f, 0.6f, covered));
        if (on != null) on.volume = Mathf.MoveTowards(on.volume, target, dt * 1.5f);
        if (off != null) { off.volume = Mathf.MoveTowards(off.volume, 0f, dt * 1.5f); if (off.volume <= 0f && off.isPlaying) off.Stop(); }
        float cutoff = Current == Surface.Tunnel ? 2500f : Mathf.Lerp(22000f, 1800f, covered);
        if (filterA != null) filterA.cutoffFrequency = cutoff;
        if (filterB != null) filterB.cutoffFrequency = cutoff;
    }
}
