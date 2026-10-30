using UnityEngine;

/// <summary>
/// Something heavy mounted overhead (first use: a wall air-conditioning unit).
/// Dormant: held in place by a kinematic rigidbody.
/// Armed: rattles, harder as firing approaches.
/// Fired: released with a small downward push.
/// </summary>
public class OverheadDropHazard : Hazard
{
    [Header("Drop")]
    [SerializeField] private Rigidbody body;
    [Tooltip("Downward speed added on release, in m/s.")]
    [SerializeField] private float dropImpulse = 1.5f;
    [Tooltip("Small random spin on release so it doesn't fall perfectly flat.")]
    [SerializeField] private float releaseTumble = 0.6f;

    [Header("Rattle")]
    [SerializeField] private float rattleDistance = 0.05f;
    [SerializeField] private float rattleAngle = 4f;
    [Tooltip("Rattle strength at the start of the warning, as a fraction of full strength.")]
    [Range(0f, 1f)]
    [SerializeField] private float rattleStartStrength = 0.35f;

    private Vector3 restLocalPosition;
    private Quaternion restLocalRotation;

    public override HazardArchetype Archetype => HazardArchetype.OverheadDrop;
    public override Transform ReplayFocus => body != null ? body.transform : transform;
    public Rigidbody Body => body;
    /// <summary>Initial downward speed on release, in m/s.</summary>
    public float DropImpulse => dropImpulse;

    protected override void Awake()
    {
        if (body == null) body = GetComponentInChildren<Rigidbody>();
        restLocalPosition = body.transform.localPosition;
        restLocalRotation = body.transform.localRotation;
        base.Awake();
    }

    protected override void OnResetForLeg()
    {
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.isKinematic = true;
        body.transform.SetLocalPositionAndRotation(restLocalPosition, restLocalRotation);
    }

    protected override void WhileArmed(float progress)
    {
        float strength = Mathf.Lerp(rattleStartStrength, 1f, progress);
        Vector3 offset = Random.insideUnitSphere * (rattleDistance * strength);
        Quaternion wobble = Quaternion.Euler(
            Random.Range(-1f, 1f) * rattleAngle * strength,
            0f,
            Random.Range(-1f, 1f) * rattleAngle * strength);
        body.transform.SetLocalPositionAndRotation(restLocalPosition + offset, restLocalRotation * wobble);
    }

    protected override void OnFired()
    {
        body.transform.SetLocalPositionAndRotation(restLocalPosition, restLocalRotation);
        body.isKinematic = false;
        body.AddForce(Vector3.down * dropImpulse, ForceMode.VelocityChange);
        body.AddTorque(Random.insideUnitSphere * releaseTumble, ForceMode.VelocityChange);
    }
}
