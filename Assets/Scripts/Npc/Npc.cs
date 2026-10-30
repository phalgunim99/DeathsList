using System.Collections;
using UnityEngine;

/// <summary>
/// A bystander. Wanders between a few nearby points with pauses. Each NPC is tied to
/// one hazard (its "fate"): when cued, it walks onto a mark inside that hazard's danger
/// zone, timed to arrive before it fires, and dies if it's inside one of the hazard's
/// kill volumes while the hazard is lethal. Bodies stay where they fall.
/// Sits on the character model, next to its Animator.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Animator))]
public class Npc : MonoBehaviour
{
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FreeFallId = Animator.StringToHash("FreeFall");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private string displayName = "Someone";
    [SerializeField] private Color tint = new Color(0.45f, 0.55f, 0.7f);

    [Header("Going about their business")]
    [Tooltip("World positions to wander between. Keep them clear of every hazard's danger zone.")]
    [SerializeField] private Vector3[] idlePoints;
    [SerializeField] private float walkSpeed = 1.4f;
    [SerializeField] private Vector2 pauseSeconds = new Vector2(1.5f, 4f);
    [SerializeField] private float turnSpeed = 360f;

    [Header("Fate")]
    [Tooltip("The hazard that kills this NPC when cued.")]
    [SerializeField] private Hazard fateHazard;
    [Tooltip("Where to stand to be killed: inside the hazard's kill zone at the moment it fires.")]
    [SerializeField] private Vector3 deathMark;
    [Tooltip("Arrive this long before the hazard fires.")]
    [SerializeField] private float arriveEarlySeconds = 0.3f;
    [SerializeField] private float maxCueSpeed = 3.5f;

    [Header("Death")]
    [SerializeField] private float collapseSeconds = 0.45f;
    [Tooltip("Body colour multiplier when killed by fire.")]
    [SerializeField] private float scorchDarken = 0.25f;

    private CharacterController controller;
    private Animator animator;
    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private Collider[] fateKillVolumes;

    private int pointIndex;
    private float pauseTimer;
    private float verticalVelocity;
    private float moveSpeed;
    private bool doomed;

    public string DisplayName => displayName;
    public Hazard FateHazard => fateHazard;
    public bool IsDead { get; private set; }
    public bool IsDoomed => doomed;
    public Vector3 DeathMark => deathMark;
    public Vector3[] IdlePoints => idlePoints;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        SetColor(tint);

        if (fateHazard != null)
        {
            var volumes = fateHazard.GetComponentsInChildren<KillVolume>(true);
            fateKillVolumes = new Collider[volumes.Length];
            for (int i = 0; i < volumes.Length; i++) fateKillVolumes[i] = volumes[i].GetComponent<Collider>();
        }

        pointIndex = idlePoints != null && idlePoints.Length > 0 ? Random.Range(0, idlePoints.Length) : 0;
        pauseTimer = Random.Range(0f, pauseSeconds.y);
        animator.SetFloat(MotionSpeedId, 1f);
        animator.SetBool(GroundedId, true);
    }

    private void Update()
    {
        if (IsDead) return;

        Vector3 planar = Vector3.zero;
        if (doomed)
        {
            planar = StepToward(deathMark, moveSpeed);
            CheckFate();
            if (IsDead) return; // the body takes over from here
        }
        else if (idlePoints != null && idlePoints.Length > 0)
        {
            if (pauseTimer > 0f)
            {
                pauseTimer -= Time.deltaTime;
            }
            else
            {
                planar = StepToward(idlePoints[pointIndex], walkSpeed);
                if (planar == Vector3.zero)
                {
                    pointIndex = (pointIndex + 1 + Random.Range(0, Mathf.Max(1, idlePoints.Length - 1))) % idlePoints.Length;
                    pauseTimer = Random.Range(pauseSeconds.x, pauseSeconds.y);
                }
            }
        }

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += -20f * Time.deltaTime;
        controller.Move((planar + Vector3.up * verticalVelocity) * Time.deltaTime);

        animator.SetFloat(SpeedId, planar.magnitude, 0.1f, Time.deltaTime);
    }

    /// <summary>Planar velocity toward a point, or zero once there. Also turns to face the way it's going.</summary>
    private Vector3 StepToward(Vector3 point, float speed)
    {
        Vector3 to = point - transform.position;
        to.y = 0f;
        if (to.magnitude < 0.15f) return Vector3.zero;
        Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        return to.normalized * Mathf.Min(speed, to.magnitude / Mathf.Max(Time.deltaTime, 0.0001f));
    }

    /// <summary>
    /// Sends the NPC to its death mark so it arrives just before the hazard fires.
    /// Call right after arming the hazard. Returns false if it has no fate.
    /// </summary>
    public bool Cue(float secondsUntilFire)
    {
        if (IsDead || fateHazard == null) return false;
        doomed = true;
        Vector3 to = deathMark - transform.position;
        to.y = 0f;
        float time = Mathf.Max(0.3f, secondsUntilFire - arriveEarlySeconds);
        moveSpeed = Mathf.Clamp(to.magnitude / time, walkSpeed, maxCueSpeed);
        return true;
    }

    private void CheckFate()
    {
        if (fateHazard == null || !fateHazard.IsLethal || fateKillVolumes == null) return;
        foreach (var volume in fateKillVolumes)
        {
            if (VolumeOverlap.Contains(volume, controller))
            {
                Die(fateHazard.Archetype == HazardArchetype.AreaDenial);
                return;
            }
        }
    }

    private void Die(bool scorched)
    {
        if (IsDead) return;
        IsDead = true;
        doomed = false;
        animator.SetFloat(SpeedId, 0f);
        animator.SetBool(GroundedId, false);
        animator.SetBool(FreeFallId, true);
        if (scorched) SetColor(tint * scorchDarken);
        StartCoroutine(Collapse());
    }

    // Tips the body over onto the ground (or pit floor) and leaves it there.
    private IEnumerator Collapse()
    {
        controller.enabled = false;
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Quaternion endRot = Quaternion.Euler(-85f, startRot.eulerAngles.y, 0f);

        float groundY = startPos.y;
        if (Physics.Raycast(startPos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            groundY = hit.point.y;
        Vector3 endPos = new Vector3(startPos.x, groundY + 0.15f, startPos.z);

        for (float t = 0f; t < collapseSeconds; t += Time.deltaTime)
        {
            float k = t / collapseSeconds;
            float eased = k * k;
            transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, eased), Quaternion.Slerp(startRot, endRot, eased));
            yield return null;
        }
        transform.SetPositionAndRotation(endPos, endRot);
        animator.enabled = false; // hold the pose
    }

    private void SetColor(Color c)
    {
        foreach (var r in renderers)
        {
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(block);
        }
    }

    // The Starter Assets clips fire these; NPCs don't play footsteps.
    private void OnFootstep(AnimationEvent animationEvent) { }
    private void OnLand(AnimationEvent animationEvent) { }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f);
        if (idlePoints != null)
            for (int i = 0; i < idlePoints.Length; i++)
            {
                Gizmos.DrawWireSphere(idlePoints[i], 0.25f);
                if (i > 0) Gizmos.DrawLine(idlePoints[i - 1], idlePoints[i]);
            }
        if (fateHazard != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(deathMark, 0.35f);
            Gizmos.DrawLine(deathMark, fateHazard.transform.position);
        }
    }
}
