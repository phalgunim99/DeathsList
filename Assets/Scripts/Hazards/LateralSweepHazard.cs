using UnityEngine;

/// <summary>
/// A runaway vehicle that sweeps across the street on a fixed path.
/// Dormant: unchocked wheels and a slight back-and-forth roll.
/// Armed: the handbrake pops (audio cue), it lurches and starts to creep, brake lights flicker.
/// Fired: accelerates along the path to its end. Counterplay: time the gap.
/// </summary>
public class LateralSweepHazard : Hazard
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Vehicle")]
    [Tooltip("Kinematic rigidbody on the vehicle body. Must share a parent with Path End.")]
    [SerializeField] private Rigidbody body;
    [Tooltip("Where the vehicle stops. The path is a straight line from the body's rest position to here.")]
    [SerializeField] private Transform pathEnd;
    [SerializeField] private float acceleration = 9f;
    [SerializeField] private float maxSpeed = 14f;

    [Header("Wheels")]
    [SerializeField] private Transform[] wheels;
    [SerializeField] private float wheelRadius = 0.4f;
    [Tooltip("Wheel's local spin axis. A Unity cylinder's long axis is local Y.")]
    [SerializeField] private Vector3 wheelSpinAxis = Vector3.up;

    [Header("Tell: slight roll")]
    [SerializeField] private float rollDistance = 0.04f;
    [SerializeField] private float rollPeriod = 3f;

    [Header("Armed: handbrake pop")]
    [Tooltip("Instant jolt along the path when the handbrake releases.")]
    [SerializeField] private float lurchDistance = 0.12f;
    [Tooltip("Extra creep along the path by the time it fires.")]
    [SerializeField] private float creepDistance = 0.3f;
    [SerializeField] private Renderer[] brakeLights;
    [SerializeField] private Color brakeLightColor = new Color(1f, 0.1f, 0.05f);
    [SerializeField] private float brakeLightIntensity = 4f;
    [SerializeField] private float brakeLightFlickerHz = 5f;

    private Vector3 restLocalPosition;
    private Quaternion restLocalRotation;
    private Vector3 pathDirectionLocal;
    private float pathLength;
    private Quaternion[] wheelRest;
    private Material[] brakeLightMaterials;

    private float offset;        // distance along the path from rest
    private float speed;
    private bool moving;

    public override HazardArchetype Archetype => HazardArchetype.LateralSweep;
    public override Transform ReplayFocus => body != null ? body.transform : transform;

    /// <summary>World-space start and end of the sweep (body rest position to path end).</summary>
    public Vector3 PathStartWorld
    {
        get
        {
            // Before Awake (in the editor, or when the spawner validates at startup) the body is still at rest.
            if (!awake) return body.transform.position;
            return body.transform.parent != null ? body.transform.parent.TransformPoint(restLocalPosition) : restLocalPosition;
        }
    }
    public Vector3 PathEndWorld => pathEnd.position;
    public Rigidbody Body => body;
    public float Acceleration => acceleration;
    public float MaxSpeed => maxSpeed;

    private bool awake;

    protected override void Awake()
    {
        awake = true;
        restLocalPosition = body.transform.localPosition;
        restLocalRotation = body.transform.localRotation;
        Vector3 toEnd = pathEnd.localPosition - restLocalPosition;
        pathLength = toEnd.magnitude;
        pathDirectionLocal = pathLength > 0.001f ? toEnd / pathLength : Vector3.forward;

        wheelRest = new Quaternion[wheels.Length];
        for (int i = 0; i < wheels.Length; i++) wheelRest[i] = wheels[i].localRotation;

        brakeLightMaterials = new Material[brakeLights.Length];
        for (int i = 0; i < brakeLights.Length; i++)
        {
            brakeLightMaterials[i] = new Material(brakeLights[i].sharedMaterial);
            brakeLightMaterials[i].EnableKeyword("_EMISSION");
            brakeLights[i].sharedMaterial = brakeLightMaterials[i];
        }

        base.Awake();
    }

    private void OnDestroy()
    {
        if (brakeLightMaterials == null) return;
        foreach (var m in brakeLightMaterials) if (m != null) Destroy(m);
    }

    protected override void OnResetForLeg()
    {
        moving = false;
        speed = 0f;
        offset = 0f;
        body.transform.SetLocalPositionAndRotation(restLocalPosition, restLocalRotation);
        for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = wheelRest[i];
        SetBrakeLights(0f);
    }

    protected override void WhileDormant()
    {
        float roll = Mathf.Sin(Time.time * 2f * Mathf.PI / rollPeriod) * rollDistance;
        PoseAt(roll);
    }

    protected override void OnArmed()
    {
        PoseAt(lurchDistance);
    }

    protected override void WhileArmed(float progress)
    {
        PoseAt(lurchDistance + creepDistance * progress * progress);
        bool on = Mathf.Repeat(Time.time * brakeLightFlickerHz, 1f) < 0.5f;
        SetBrakeLights(on ? brakeLightIntensity : 0f);
    }

    protected override void OnFired()
    {
        SetBrakeLights(0f);
        speed = 0f;
        moving = true;
    }

    private void FixedUpdate()
    {
        if (!moving) return;

        speed = Mathf.Min(maxSpeed, speed + acceleration * Time.fixedDeltaTime);
        float next = Mathf.Min(pathLength, offset + speed * Time.fixedDeltaTime);
        SpinWheels(next - offset);
        offset = next;

        Transform parent = body.transform.parent;
        Vector3 local = restLocalPosition + pathDirectionLocal * offset;
        body.MovePosition(parent != null ? parent.TransformPoint(local) : local);

        if (offset >= pathLength)
        {
            moving = false;
            EndFiringEarly(); // stopped against the far side: no longer a threat
        }
    }

    protected override void OnSpent()
    {
        moving = false;
    }

    private void PoseAt(float distance)
    {
        SpinWheels(distance - offset);
        offset = distance;
        body.transform.localPosition = restLocalPosition + pathDirectionLocal * offset;
    }

    private void SpinWheels(float distance)
    {
        if (wheelRadius <= 0f || Mathf.Approximately(distance, 0f)) return;
        float degrees = distance / wheelRadius * Mathf.Rad2Deg;
        foreach (var wheel in wheels)
            wheel.Rotate(wheelSpinAxis, degrees, Space.Self);
    }

    private void SetBrakeLights(float intensity)
    {
        Color c = brakeLightColor * intensity;
        foreach (var m in brakeLightMaterials) m.SetColor(EmissionColorId, c);
    }
}
