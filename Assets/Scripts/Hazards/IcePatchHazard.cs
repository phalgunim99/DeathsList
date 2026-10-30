using UnityEngine;

/// <summary>
/// A frosted patch under a leaking coolant pipe. The static tell is the frost and the
/// drip. Armed: the pipe sprays coolant (hiss and mist). Fired: the patch glazes over and,
/// for the active window, anyone on it slides in the push direction with almost no
/// steering. Then it melts back to frost.
/// </summary>
public class IcePatchHazard : DisplacementHazard
{
    [Header("Ice")]
    [SerializeField] private Renderer surface;
    [SerializeField] private Material frostMaterial;
    [SerializeField] private Material slickMaterial;
    [Tooltip("Glints over the patch while it's slick.")]
    [SerializeField] private ParticleSystem glints;

    protected override void OnResetForLeg()
    {
        if (surface != null) surface.sharedMaterial = frostMaterial;
        if (glints != null) glints.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    protected override void OnFired()
    {
        if (surface != null) surface.sharedMaterial = slickMaterial;
        if (glints != null) glints.Play(true);
    }

    protected override void OnSpent()
    {
        if (surface != null) surface.sharedMaterial = frostMaterial;
        if (glints != null) glints.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}
