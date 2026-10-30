using UnityEngine;

/// <summary>
/// Base for two-stage hazards.
/// Stage one: the player passing through a DisturbanceVolume nudges it. It gives a small
///   visible and audible reaction but does not arm.
/// Stage two: after a delay picked from Delay Range (5-12 s by default) it fires, wherever
///   the player is by then. The normal contract still applies: it arms first, playing its
///   full cue for armSeconds, so it never kills without warning. If it lost this leg's arm
///   roll it settles instead, so a disturbed hazard is a threat but not a promise.
/// Chains: when it fires it disturbs each linked cascade, or arms any other linked hazard.
/// </summary>
public abstract class CascadeHazard : Hazard
{
    [Header("Cascade")]
    [Tooltip("Seconds from being disturbed to firing (the arming cue plays in the last armSeconds).")]
    [SerializeField] private Vector2 delayRange = new Vector2(5f, 12f);
    [Tooltip("Hazards this one sets off when it fires. Cascades are disturbed; anything else is armed (if it won its roll).")]
    [SerializeField] private Hazard[] links = new Hazard[0];
    [Tooltip("Chance each link is set off.")]
    [Range(0f, 1f)]
    [SerializeField] private float linkChance = 1f;

    public bool IsDisturbed { get; private set; }
    public Vector2 DelayRange => delayRange;
    public Hazard[] Links => links;

    private float disturbedFor;
    private float fireDelay;

    public override HazardArchetype Archetype => HazardArchetype.Cascade;

    /// <summary>Stage one. Ignored unless dormant and not already disturbed.</summary>
    public void Disturb()
    {
        if (CurrentState != State.Dormant || IsDisturbed) return;
        IsDisturbed = true;
        disturbedFor = 0f;
        fireDelay = Random.Range(delayRange.x, delayRange.y);
        OnDisturbed();
    }

    protected override void WhileDormant()
    {
        if (!IsDisturbed) return;
        disturbedFor += Time.deltaTime;
        float armAt = fireDelay - ArmSeconds;
        WhileDisturbed(Mathf.Clamp01(disturbedFor / Mathf.Max(0.01f, armAt)));
        if (disturbedFor < armAt) return;

        IsDisturbed = false;
        if (!Arm()) OnSettled(); // lost its roll: it rocks back and stays put
    }

    protected override void OnResetForLeg()
    {
        IsDisturbed = false;
        disturbedFor = 0f;
        OnCascadeReset();
    }

    protected override void OnFired()
    {
        OnCollapse();
        foreach (var link in links)
        {
            if (link == null || link == this || Random.value > linkChance) continue;
            if (link is CascadeHazard cascade) cascade.Disturb();
            else link.Arm();
        }
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        // The arming cue plays inside the delay, so the shortest delay must leave room for it.
        float min = ArmSeconds + 0.5f;
        if (delayRange.x < min) delayRange.x = min;
        if (delayRange.y < delayRange.x) delayRange.y = delayRange.x;
    }

    // ---- Hooks for concrete cascades ----
    /// <summary>The small reaction when nudged.</summary>
    protected abstract void OnDisturbed();
    /// <summary>Every frame while disturbed and waiting; progress 0-1 toward arming.</summary>
    protected virtual void WhileDisturbed(float progress) { }
    /// <summary>Disturbed but lost its roll: it settles back.</summary>
    protected virtual void OnSettled() { }
    /// <summary>It fires: collapse, spill, burst.</summary>
    protected abstract void OnCollapse();
    protected virtual void OnCascadeReset() { }
}
