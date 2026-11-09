using UnityEngine;

/// <summary>
/// A guard or prisoner in the Blackridge compound. Stands at a post or walks a waypoint route
/// (looping or back-and-forth), pausing at each point. Drives the Idle/Walk animator: the Starter
/// Assets walk is in-place and authored for 2 m/s, so playback is scaled to the actual walking speed.
/// Moves by transform (routes are authored clear of obstacles); the capsule lets the player bump into it.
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

    private Animator animator;
    private int index;
    private int step = 1;
    private float pause;

    public Role CharacterRole => role;
    public bool IsGuard => role == Role.Guard;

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
        // Stagger idles and pauses so groups don't move in lockstep.
        pause = Random.Range(0f, pauseSeconds.y);
        animator.Update(Random.Range(0f, 4f));
    }

    private void Update()
    {
        float speed = 0f;
        if (routine != Routine.Stand && waypoints != null && waypoints.Length > 1)
        {
            if (pause > 0f) pause -= Time.deltaTime;
            else speed = WalkTowardsWaypoint();
        }
        animator.SetFloat(SpeedId, speed);
        animator.SetFloat(MotionSpeedId, speed > 0f ? speed / walkClipSpeed : 1f);
    }

    private float WalkTowardsWaypoint()
    {
        Vector3 target = waypoints[index];
        Vector3 to = target - transform.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.magnitude < 0.05f)
        {
            transform.position = target;
            Advance();
            pause = Random.Range(pauseSeconds.x, pauseSeconds.y);
            return 0f;
        }
        Quaternion face = Quaternion.LookRotation(flat);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, face, turnSpeed * Time.deltaTime);
        // Turn mostly on the spot before setting off.
        float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, flat.normalized));
        float speed = walkSpeed * facing * facing;
        Vector3 move = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        transform.position = move;
        return speed;
    }

    private void Advance()
    {
        if (routine == Routine.Loop) { index = (index + 1) % waypoints.Length; return; }
        if (index + step < 0 || index + step >= waypoints.Length) step = -step;
        index += step;
    }

    private void OnDrawGizmosSelected()
    {
        if (waypoints == null) return;
        Gizmos.color = role == Role.Guard ? new Color(0.2f, 0.4f, 1f) : new Color(1f, 0.6f, 0.2f);
        for (int i = 1; i < waypoints.Length; i++) Gizmos.DrawLine(waypoints[i - 1], waypoints[i]);
        if (routine == Routine.Loop && waypoints.Length > 2) Gizmos.DrawLine(waypoints[waypoints.Length - 1], waypoints[0]);
    }
}
