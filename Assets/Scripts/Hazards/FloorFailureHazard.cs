using UnityEngine;

/// <summary>
/// A grate over a pit that collapses under the player.
/// Dormant: discoloured metal with a slight sag (authored into the panel in the scene).
/// Armed: it creaks (audio cue) and visibly shudders and dips underfoot.
/// Fired: the walkable surface is removed and the panel swings down into the pit.
/// The open pit stays visible (and its kill volume can stay lethal) until reset.
/// Counterplay: walk the edges.
/// </summary>
public class FloorFailureHazard : Hazard
{
    [Header("Grate")]
    [Tooltip("The collider the player walks on. Disabled when the grate fails.")]
    [SerializeField] private Collider walkSurface;
    [Tooltip("Pivot along one edge of the panel. Rotates about its local X axis to swing the panel down.")]
    [SerializeField] private Transform panelHinge;

    [Header("Collapse")]
    [SerializeField] private float collapseAngle = 75f;
    [SerializeField] private float collapseDrop = 0.5f;
    [SerializeField] private float collapseSeconds = 0.35f;

    [Header("Armed: creak and shudder")]
    [SerializeField] private float armedSag = 0.06f;
    [SerializeField] private float shudderDistance = 0.012f;
    [SerializeField] private float shudderAngle = 0.8f;

    private Vector3 hingeRestPosition;
    private Quaternion hingeRestRotation;

    public override HazardArchetype Archetype => HazardArchetype.FloorFailure;
    public override Transform ReplayFocus => panelHinge != null ? panelHinge : transform;

    protected override void Awake()
    {
        hingeRestPosition = panelHinge.localPosition;
        hingeRestRotation = panelHinge.localRotation;
        base.Awake();
    }

    protected override void OnResetForLeg()
    {
        if (walkSurface != null) walkSurface.enabled = true;
        panelHinge.SetLocalPositionAndRotation(hingeRestPosition, hingeRestRotation);
    }

    protected override void WhileArmed(float progress)
    {
        // Sags further as it approaches failure, with a fine shudder on top.
        float strength = Mathf.Lerp(0.3f, 1f, progress);
        Vector3 jitter = Random.insideUnitSphere * (shudderDistance * strength);
        Quaternion tilt = Quaternion.Euler(Random.Range(-1f, 1f) * shudderAngle * strength, 0f,
                                           Random.Range(-1f, 1f) * shudderAngle * strength);
        panelHinge.SetLocalPositionAndRotation(
            hingeRestPosition + Vector3.down * (armedSag * progress) + jitter,
            hingeRestRotation * tilt);
    }

    protected override void OnFired()
    {
        if (walkSurface != null) walkSurface.enabled = false;
        PoseCollapse(0f);
    }

    protected override void WhileFiring(float progress)
    {
        float elapsed = progress * LethalSeconds;
        PoseCollapse(collapseSeconds > 0f ? Mathf.Clamp01(elapsed / collapseSeconds) : 1f);
    }

    protected override void OnSpent()
    {
        PoseCollapse(1f);
    }

    private void PoseCollapse(float t)
    {
        float eased = t * t; // accelerates like a fall
        panelHinge.SetLocalPositionAndRotation(
            hingeRestPosition + Vector3.down * (collapseDrop * eased),
            hingeRestRotation * Quaternion.Euler(collapseAngle * eased, 0f, 0f));
    }
}
