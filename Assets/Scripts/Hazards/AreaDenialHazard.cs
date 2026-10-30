using UnityEngine;

/// <summary>
/// A gas ignition that makes an area lethal for a short time.
/// Dormant: a hissing pipe with faint vapour, and a warped manhole cover (static scene dressing).
/// Armed: the hiss spikes (louder, rising pitch), vapour thickens, the air shimmers.
/// Fired: a fireball fills the lethal radius for lethalSeconds and leaves a scorch mark.
/// Counterplay: route wide.
/// </summary>
public class AreaDenialHazard : Hazard
{
    [Header("Ignition")]
    [Tooltip("Visual only. Scaled from zero to the lethal diameter; its scale is what the replay records.")]
    [SerializeField] private Transform fireball;
    [Tooltip("Match the kill volume's radius.")]
    [SerializeField] private float lethalRadius = 2.8f;
    [SerializeField] private float flareSeconds = 0.15f;
    [Tooltip("Fraction of the lethal window spent dying down at the end.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float fadeFraction = 0.25f;
    [SerializeField] private float flicker = 0.08f;
    [Tooltip("Left behind after ignition. Hidden again on reset.")]
    [SerializeField] private GameObject scorchMark;

    [Header("Tell: hissing pipe")]
    [SerializeField] private AudioSource hissLoop;
    [SerializeField] private float hissIdleVolume = 0.25f;
    [SerializeField] private float hissArmedVolume = 1f;
    [SerializeField] private float hissArmedPitch = 1.35f;
    [SerializeField] private ParticleSystem vapour;
    [SerializeField] private float vapourIdleRate = 6f;
    [SerializeField] private float vapourArmedRate = 70f;

    [Header("Armed: shimmer")]
    [SerializeField] private ParticleSystem shimmer;

    public override HazardArchetype Archetype => HazardArchetype.AreaDenial;
    public override Transform ReplayFocus => fireball != null ? fireball : transform;
    public float LethalRadius => lethalRadius;

    protected override void OnResetForLeg()
    {
        if (fireball != null) fireball.localScale = Vector3.zero;
        if (scorchMark != null) scorchMark.SetActive(false);

        if (hissLoop != null)
        {
            hissLoop.volume = hissIdleVolume;
            hissLoop.pitch = 1f;
            if (!hissLoop.isPlaying && hissLoop.isActiveAndEnabled) hissLoop.Play();
        }
        SetVapourRate(vapourIdleRate);
        if (shimmer != null) shimmer.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    protected override void OnArmed()
    {
        if (hissLoop != null) hissLoop.volume = hissArmedVolume;
        SetVapourRate(vapourArmedRate);
        if (shimmer != null) shimmer.Play(true);
    }

    protected override void WhileArmed(float progress)
    {
        if (hissLoop != null) hissLoop.pitch = Mathf.Lerp(1f, hissArmedPitch, progress);
    }

    protected override void OnFired()
    {
        if (shimmer != null) shimmer.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        SetVapourRate(0f);
        if (hissLoop != null) { hissLoop.volume = hissIdleVolume * 0.5f; hissLoop.pitch = 0.8f; }
        if (scorchMark != null) scorchMark.SetActive(true);
    }

    protected override void WhileFiring(float progress)
    {
        if (fireball == null) return;

        float elapsed = progress * LethalSeconds;
        float grow = flareSeconds > 0f ? Mathf.Clamp01(elapsed / flareSeconds) : 1f;
        float fade = progress > 1f - fadeFraction ? Mathf.InverseLerp(1f, 1f - fadeFraction, progress) : 1f;
        float wobble = 1f + Mathf.Sin(Time.time * 47f) * flicker + Mathf.Sin(Time.time * 29f) * flicker * 0.5f;

        float diameter = lethalRadius * 2f * grow * fade * wobble;
        fireball.localScale = new Vector3(diameter, diameter * 0.75f, diameter);
    }

    protected override void OnSpent()
    {
        if (fireball != null) fireball.localScale = Vector3.zero;
        SetVapourRate(vapourIdleRate * 0.5f);
        if (hissLoop != null) hissLoop.pitch = 1f;
    }

    private void SetVapourRate(float rate)
    {
        if (vapour == null) return;
        var emission = vapour.emission;
        emission.rateOverTime = rate;
        if (rate > 0f && !vapour.isPlaying) vapour.Play(true);
    }
}
