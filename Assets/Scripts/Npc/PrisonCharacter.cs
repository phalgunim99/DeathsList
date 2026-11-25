using UnityEngine;

/// <summary>
/// A guard or prisoner in the Blackridge compound. Stands at a post or walks a waypoint route
/// (looping or back-and-forth), pausing at each point. Drives the Idle/Walk animator: the Starter
/// Assets walk is in-place and authored for 2 m/s, so playback is scaled to the actual walking speed.
/// Moves by transform (routes are authored clear of obstacles); the capsule lets the player bump into it.
///
/// Other behaviour (GuardPerception) can take over with MoveTo / Hold / Face, then ReleaseOverride:
/// the character walks back to its route or post and carries on.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PrisonCharacter : MonoBehaviour
{
    public enum Role { Guard, Prisoner }
    public enum Routine { Stand, Loop, PingPong }

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");

    [SerializeField] private Role role = Role.Prisoner;
    [SerializeField] private Routine routine = Routine.Stand;
    [Tooltip("World-space waypoints for Loop / PingPong routines.")]
    [SerializeField] private Vector3[] waypoints;
    [SerializeField] private float walkSpeed = 1.3f;
    [SerializeField] private Vector2 pauseSeconds = new Vector2(1f, 3f);
    [SerializeField] private float turnSpeed = 240f;
    [Tooltip("Ground speed the walk clip was authored for (Starter Assets: 2 m/s).")]
    [SerializeField] private float walkClipSpeed = 2f;
    [Tooltip("What stops a character walking during an override (it never walks through these).")]
    [SerializeField] private LayerMask obstacleMask = ~((1 << 1) | (1 << 2));

    private Animator animator;
    private int index;
    private int step = 1;
    private float pause;

    private Vector3 home;
    private Quaternion homeRotation;
    private bool returning;
    private bool overriding;
    private bool overrideMoving;
    private Vector3 overrideTarget;
    private float overrideSpeed;

    public Role CharacterRole => role;
    public bool IsGuard => role == Role.Guard;
    public Routine CurrentRoutine => routine;
    public Vector3[] Waypoints => waypoints;
    /// <summary>True once a MoveTo has reached its target, or been stopped by an obstacle.</summary>
    public bool OverrideArrived { get; private set; }

    public void Configure(Role newRole, Routine newRoutine, Vector3[] points, float speed)
    {
        role = newRole;
        routine = newRoutine;
        waypoints = points;
        walkSpeed = speed;
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        home = transform.position;
        homeRotation = transform.rotation;
        // Stagger idles and pauses so groups don't move in lockstep.
        pause = Random.Range(0f, pauseSeconds.y);
        animator.Update(Random.Range(0f, 4f));
    }

    // ---- Override API ----

    public void MoveTo(Vector3 target, float speed)
    {
        overriding = true;
        overrideMoving = true;
        overrideTarget = new Vector3(target.x, transform.position.y, target.z);
        overrideSpeed = speed;
        OverrideArrived = false;
    }

    public void Hold()
    {
        overriding = true;
        overrideMoving = false;
    }

    /// <summary>Turns on the spot toward a point; returns true once facing it.</summary>
    public bool Face(Vector3 point, float degreesPerSecond)
    {
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.0001f) return true;
        var want = Quaternion.LookRotation(flat);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, degreesPerSecond * Time.deltaTime);
        return Quaternion.Angle(transform.rotation, want) < 3f;
    }

    public void SetYaw(float yaw) => transform.rotation = Quaternion.Euler(0f, yaw, 0f);

    public void ReleaseOverride()
    {
        if (!overriding) return;
        overriding = false;
        overrideMoving = false;
        returning = true;
        pause = 0.5f;
    }

    private void Update()
    {
        // Guards freeze in place (pose included) while a catch plays out.
        if (role == Role.Guard)
        {
            bool frozen = StealthDirector.GuardsFrozen;
            animator.speed = frozen ? 0f : 1f;
            if (frozen) return;
        }
        float speed = 0f;
        if (overriding)
        {
            if (overrideMoving)
            {
                speed = StepTowards(overrideTarget, overrideSpeed, true, out bool arrived);
                if (arrived) { overrideMoving = false; OverrideArrived = true; }
            }
        }
        else if (returning)
        {
            // Back to the route (current waypoint) or the post.
            Vector3 target = routine == Routine.Stand || waypoints == null || waypoints.Length < 2 ? home : waypoints[index];
            speed = StepTowards(target, walkSpeed, false, out bool arrived);
            if (arrived)
            {
                returning = false;
                if (routine == Routine.Stand) transform.rotation = homeRotation;
            }
        }
        else if (routine != Routine.Stand && waypoints != null && waypoints.Length > 1)
        {
            if (pause > 0f) pause -= Time.deltaTime;
            else
            {
                speed = StepTowards(waypoints[index], walkSpeed, false, out bool arrived);
                if (arrived)
                {
                    Advance();
                    pause = Random.Range(pauseSeconds.x, pauseSeconds.y);
                }
            }
        }
        animator.SetFloat(SpeedId, speed);
        animator.SetFloat(MotionSpeedId, speed > 0f ? speed / walkClipSpeed : 1f);
    }

    private float StepTowards(Vector3 target, float walk, bool checkObstacles, out bool arrived)
    {
        Vector3 to = target - transform.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        arrived = false;
        if (flat.magnitude < 0.05f)
        {
            transform.position = target;
            arrived = true;
            return 0f;
        }
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), turnSpeed * Time.deltaTime);
        // Turn mostly on the spot before setting off.
        float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, flat.normalized));
        float speed = walk * facing * facing;
        float stepLen = speed * Time.deltaTime;
        if (checkObstacles && Blocked(flat.normalized, stepLen + 0.35f))
        {
            arrived = true;   // can't get any closer without walking through something
            return 0f;
        }
        transform.position = Vector3.MoveTowards(transform.position, target, stepLen);
        return speed;
    }

    private bool Blocked(Vector3 dir, float distance)
    {
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        foreach (var hit in Physics.SphereCastAll(origin, 0.2f, dir, distance, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.collider is CharacterController) continue;   // never stop for the player
            return true;
        }
        return false;
    }

    private void Advance()
    {
        if (routine == Routine.Loop) { index = (index + 1) % waypoints.Length; return; }
        if (index + step < 0 || index + step >= waypoints.Length) step = -step;
        index += step;
    }

    // Patrol paths: always drawn for guards, for prisoners only when selected.
    private void OnDrawGizmos() { if (role == Role.Guard) DrawPath(); }
    private void OnDrawGizmosSelected() { if (role != Role.Guard) DrawPath(); }

    private void DrawPath()
    {
        Gizmos.color = role == Role.Guard ? new Color(0.25f, 0.55f, 1f) : new Color(1f, 0.6f, 0.2f);
        if (waypoints == null || waypoints.Length == 0)
        {
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.05f, 0.35f);
            return;
        }
        for (int i = 0; i < waypoints.Length; i++)
        {
            Gizmos.DrawSphere(waypoints[i] + Vector3.up * 0.1f, 0.18f);
            if (i > 0) Gizmos.DrawLine(waypoints[i - 1] + Vector3.up * 0.1f, waypoints[i] + Vector3.up * 0.1f);
        }
        if (routine == Routine.Loop && waypoints.Length > 2)
            Gizmos.DrawLine(waypoints[waypoints.Length - 1] + Vector3.up * 0.1f, waypoints[0] + Vector3.up * 0.1f);
    }

    // The walk clips carry footstep and landing events (the player's steps use them). Guards and prisoners make no step
    // sounds yet, but every event needs a receiver: without these, every footstep of every NPC logs an error.
    private void OnFootstep(AnimationEvent e) { }
    private void OnLand(AnimationEvent e) { }
}
