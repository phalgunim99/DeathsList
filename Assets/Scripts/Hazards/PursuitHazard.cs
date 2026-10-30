using System.Collections;
using UnityEngine;

/// <summary>
/// Base for hazards that chase the player along the route rather than crossing it.
/// Dormant: parked behind the player's line, with its static tell.
/// Armed: it comes from behind, so the cue is loud directional audio from where it is,
///        plus a camera shake.
/// Fired: it follows a fixed path of waypoints, accelerating to a top speed below the
///        player's sprint, lethal the whole time it's moving. At the last waypoint it
///        crashes and despawns, ending the lethal window early.
/// Answer: sustained sprint, no stopping.
/// Set lethalSeconds at least as long as the run takes; the end point is what stops it.
/// </summary>
public abstract class PursuitHazard : Hazard
{
    [Header("Pursuit")]
    [Tooltip("The thing that moves. Its kill volumes travel with it.")]
    [SerializeField] protected Transform mover;
    [Tooltip("Route to follow after leaving its rest position. The last point is where it crashes.")]
    [SerializeField] protected Transform[] waypoints;
    [SerializeField] private float acceleration = 2.5f;
    [Tooltip("Keep below the player's sprint speed (6.5) so a sprint, and only a sprint, escapes it.")]
    [SerializeField] private float maxSpeed = 5.6f;
    [Tooltip("Seconds for the crash before it disappears.")]
    [SerializeField] private float crashSeconds = 0.5f;

    [Header("Cue from behind")]
    [SerializeField] private float armShake = 0.25f;
    [Tooltip("While it rolls, the camera shakes harder the closer it gets, within this range.")]
    [SerializeField] private float proximityRange = 14f;
    [SerializeField] private float proximityShake = 0.35f;
    [Tooltip("Looping sound while it moves (3D, so it's heard from where it is).")]
    [SerializeField] private AudioSource movingLoop;
    [SerializeField] private ParticleSystem crashBurst;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private Vector3[] path;          // world: rest position, then waypoints
    private float[] cumulative;
    private float distance, speed;
    private bool moving;
    private PlayerCamera playerCamera;
    private PlayerController player;
    private Coroutine crash;

    public override HazardArchetype Archetype => HazardArchetype.Pursuit;
    public override Transform ReplayFocus => mover != null ? mover : transform;
    public Transform Mover => mover;
    public float Acceleration => acceleration;
    public float MaxSpeed => maxSpeed;

    /// <summary>World-space path: rest position followed by the waypoints.</summary>
    public Vector3[] PathWorld
    {
        get
        {
            var p = new Vector3[(waypoints?.Length ?? 0) + 1];
            p[0] = Application.isPlaying && path != null ? path[0] : mover.position;
            for (int i = 0; i < p.Length - 1; i++) p[i + 1] = waypoints[i].position;
            return p;
        }
    }

    protected override void Awake()
    {
        restPosition = mover.position;
        restRotation = mover.rotation;
        path = PathWorld;
        path[0] = restPosition;
        cumulative = new float[path.Length];
        for (int i = 1; i < path.Length; i++) cumulative[i] = cumulative[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        playerCamera = FindFirstObjectByType<PlayerCamera>();
        player = FindFirstObjectByType<PlayerController>();
        base.Awake();
    }

    protected override void OnResetForLeg()
    {
        if (crash != null) { StopCoroutine(crash); crash = null; }
        moving = false;
        distance = 0f;
        speed = 0f;
        mover.gameObject.SetActive(true);
        mover.SetPositionAndRotation(restPosition, restRotation);
        mover.localScale = Vector3.one;
        if (movingLoop != null) movingLoop.Stop();
        OnPursuitReset();
    }

    protected override void OnArmed()
    {
        if (playerCamera != null) playerCamera.AddShake(armShake, ArmSeconds);
        OnPursuitArmed();
    }

    protected override void OnFired()
    {
        moving = true;
        speed = 0f;
        if (movingLoop != null) movingLoop.Play();
        OnPursuitStart();
    }

    private void FixedUpdate()
    {
        if (!moving) return;
        speed = Mathf.Min(maxSpeed, speed + acceleration * Time.fixedDeltaTime);
        float total = cumulative[cumulative.Length - 1];
        float next = Mathf.Min(total, distance + speed * Time.fixedDeltaTime);
        float delta = next - distance;
        distance = next;

        Pose(distance, out Vector3 pos, out Vector3 dir);
        mover.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
        OnMoved(delta, speed);

        // The closer it gets, the harder the camera shakes.
        if (playerCamera != null && player != null && !player.IsDead)
        {
            float d = Vector3.Distance(player.transform.position, mover.position);
            if (d < proximityRange) playerCamera.AddShake(proximityShake * (1f - d / proximityRange), 0.2f);
        }

        if (distance >= total)
        {
            moving = false;
            EndFiringEarly();
            crash = StartCoroutine(Crash());
        }
    }

    private IEnumerator Crash()
    {
        if (movingLoop != null) movingLoop.Stop();
        if (crashBurst != null) { crashBurst.transform.position = mover.position + Vector3.up; crashBurst.Play(true); }
        OnCrash();
        Vector3 start = mover.localScale;
        for (float t = 0f; t < crashSeconds; t += Time.deltaTime)
        {
            mover.localScale = Vector3.Lerp(start, Vector3.zero, t / crashSeconds);
            yield return null;
        }
        mover.gameObject.SetActive(false); // despawned until the next reset
        crash = null;
    }

    protected override void OnSpent()
    {
        moving = false;
    }

    /// <summary>Position and heading at a distance along the path.</summary>
    public void Pose(float along, out Vector3 position, out Vector3 direction)
    {
        int i = 1;
        while (i < cumulative.Length - 1 && along > cumulative[i]) i++;
        float segLen = cumulative[i] - cumulative[i - 1];
        float t = segLen > 0f ? Mathf.Clamp01((along - cumulative[i - 1]) / segLen) : 1f;
        position = Vector3.Lerp(path[i - 1], path[i], t);
        direction = (path[i] - path[i - 1]).normalized;
        if (direction.sqrMagnitude < 0.0001f) direction = mover.forward;
    }

    // ---- Hooks for concrete pursuers ----
    protected virtual void OnPursuitReset() { }
    protected virtual void OnPursuitArmed() { }
    protected virtual void OnPursuitStart() { }
    /// <summary>Called every physics step while moving, with the distance moved this step.</summary>
    protected virtual void OnMoved(float distanceThisStep, float currentSpeed) { }
    protected virtual void OnCrash() { }
}
