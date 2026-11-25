using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The legs, eyes-direction and torch of one hunter. Detection is the prison guards' own: the GuardPerception on
/// this character (vision cone, awareness, hearing, dark zones) with the hunters' StealthTuning. This component
/// only moves the body: on the NavMesh (PrisonCharacter walks straight lines, which a chase can't), over fences,
/// up ladders and off ledges via NavMesh links (slower than the player at each), facing where it walks or looks.
/// The HunterSquad decides where each hunter goes; this carries it out.
///
/// PrisonCharacter stays on the object (GuardPerception requires it) but disabled: GuardPerception's Hold/MoveTo
/// calls on it go nowhere, while its Face/SetYaw turns are overridden here when moving or looking.
/// Runs after GuardPerception so its facing wins.
/// </summary>
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(NavMeshAgent))]
public class HunterBrain : MonoBehaviour
{
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");

    public static readonly List<HunterBrain> All = new List<HunterBrain>();

    [Header("Torch (second hunt on; and flicked on as a close cue)")]
    [SerializeField] private Light torch;
    [SerializeField] private Renderer torchLens;
    [SerializeField] private float torchSweepDegrees = 30f;
    [SerializeField] private float torchSweepPeriod = 2.6f;

    [Header("Crossings (slower than the player)")]
    [SerializeField] private float vaultSeconds = 1.6f;
    [SerializeField] private float climbMetresPerSecond = 1.3f;
    [SerializeField] private float dropSeconds = 1.1f;

    [Header("Animation and sound")]
    [Tooltip("Ground speed the walk clip was authored for.")]
    [SerializeField] private float walkClipSpeed = 2f;
    [SerializeField] private float maxPlaybackRate = 2.4f;
    [SerializeField] private AudioSource boots;
    [SerializeField] private AudioClip[] bootClips = new AudioClip[0];
    [SerializeField] private float turnDegreesPerSecond = 540f;

    [Header("Cues")]
    [Tooltip("Short low whistle: how they signal each other. Heard from wherever this one is.")]
    [SerializeField] private AudioSource whistle;
    [SerializeField] private AudioClip[] whistleClips = new AudioClip[0];
    [Tooltip("This one's own breathing: a quiet loop that only carries a few metres.")]
    [SerializeField] private AudioSource breath;
    [Tooltip("While cued (close to him, not seeing him) this one slows to a careful step.")]
    [SerializeField] private float creepSpeed = 1.3f;

    public GuardPerception Senses { get; private set; }
    public NavMeshAgent Agent => agent;
    public bool Crossing { get; private set; }
    public bool Looking => Time.time < lookUntil;
    public bool TorchOn => torch != null && torch.enabled;
    /// <summary>True once the current goal is reached (or there is none) and nothing is being crossed.</summary>
    public bool Arrived => !Crossing && (!hasGoal || (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f));
    public Vector3 Goal => goal;
    public float PlanarSpeed { get; private set; }
    /// <summary>Set by the squad when this one is close to the player without seeing him: torch flicked on, boots slow.</summary>
    public bool Cued { get; private set; }
    private bool torchWanted;

    private NavMeshAgent agent;
    private Animator animator;
    private bool hasGoal;
    private Vector3 goal;
    private Vector3 requested;
    private float lastRepath = -10f;
    private float lookUntil, lookStart, lookBaseYaw;
    private bool lookAround;
    private Vector3 lookAt;
    private float nextStep;
    private Vector3 progressAt;
    private float progressTime;

    /// <summary>Times this hunter has been freed after standing stuck with somewhere to go (for playtest logs).</summary>
    public int Unstuck { get; private set; }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;
        agent.autoTraverseOffMeshLink = false;
        animator = GetComponent<Animator>();
        Senses = GetComponent<GuardPerception>();
        var body = GetComponent<PrisonCharacter>();
        if (body != null) body.enabled = false;
        SetTorch(false);
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    // ---------------------------------------------------------------- commands (from the HunterSquad)

    /// <summary>Head for a point at a speed. Re-paths at most a few times a second.</summary>
    public void GoTo(Vector3 point, float speed)
    {
        lookUntil = 0f;
        agent.speed = Cued && !(Senses != null && Senses.CanSeePlayer) ? Mathf.Min(speed, creepSpeed) : speed;
        // Compare what was asked for, not where it snapped to on the NavMesh: an off-mesh target (inside the garage)
        // would otherwise look "moved" every frame and re-path every frame, and the agent barely moves.
        bool moved = !hasGoal || (point - requested).sqrMagnitude > 0.36f;
        if (moved || Time.time - lastRepath > 0.5f)
        {
            requested = point;
            if (NavMesh.SamplePosition(point, out var hit, 4f, NavMesh.AllAreas)) point = hit.position;
            goal = point;
            hasGoal = true;
            lastRepath = Time.time;
            if (agent.isOnNavMesh) agent.SetDestination(point);
        }
    }

    public void Stop()
    {
        hasGoal = false;
        if (agent.isOnNavMesh && !Crossing) agent.ResetPath();
    }

    /// <summary>Stand and scan left and right for a while.</summary>
    public void LookAround(float seconds)
    {
        Stop();
        lookAround = true;
        lookStart = Time.time;
        lookUntil = Time.time + seconds;
        lookBaseYaw = transform.eulerAngles.y;
    }

    /// <summary>Stand and look at a point (into a hiding place, at another hunter).</summary>
    public void LookAt(Vector3 point, float seconds)
    {
        Stop();
        lookAround = false;
        lookAt = point;
        lookStart = Time.time;
        lookUntil = Time.time + seconds;
    }

    public void Warp(Vector3 position, float yaw)
    {
        StopAllCoroutines();
        Crossing = false;
        hasGoal = false;
        lookUntil = 0f;
        if (NavMesh.SamplePosition(position, out var hit, 4f, NavMesh.AllAreas)) position = hit.position;
        agent.Warp(position);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>A short low whistle, nothing more.</summary>
    public void Whistle()
    {
        if (whistle == null || whistleClips.Length == 0 || !isActiveAndEnabled) return;
        whistle.pitch = Random.Range(0.94f, 1.06f);
        whistle.PlayOneShot(whistleClips[Random.Range(0, whistleClips.Length)]);
    }

    public void SetCue(bool on)
    {
        Cued = on;
        ApplyTorch();
    }

    public void SetTorch(bool on)
    {
        torchWanted = on;
        ApplyTorch();
    }

    private void ApplyTorch()
    {
        bool on = torchWanted || Cued;
        if (torch != null) torch.enabled = on;
        if (torchLens != null) torchLens.enabled = on;
    }

    // ---------------------------------------------------------------- per frame

    private void Update()
    {
        bool frozen = StealthDirector.GuardsFrozen;
        animator.speed = frozen ? 0f : 1f;
        if (agent.isOnNavMesh) agent.isStopped = frozen;
        if (frozen) return;

        if (agent.isOnNavMesh && agent.isOnOffMeshLink && !Crossing) StartCoroutine(Cross());

        Vector3 v = Crossing ? Vector3.zero : agent.velocity;
        v.y = 0f;
        PlanarSpeed = Crossing ? 2f : v.magnitude;

        var player = PlayerStealth.Active;
        if (!Crossing)
        {
            float yaw = transform.eulerAngles.y;
            if (Looking)
            {
                if (lookAround)
                {
                    float k = (Time.time - lookStart) / Mathf.Max(0.1f, lookUntil - lookStart);
                    yaw = lookBaseYaw + Mathf.Sin(k * Mathf.PI * 2f) * 70f;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, yaw, 0f), 200f * Time.deltaTime);
                }
                else Face(lookAt, 240f);
            }
            else if (PlanarSpeed > 0.3f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(v), turnDegreesPerSecond * Time.deltaTime);
            else if (Senses != null && Senses.enabled && Senses.CanSeePlayer && player != null)
                Face(player.transform.position, 300f);
        }

        CheckStuck();
        animator.SetFloat(SpeedId, Mathf.Min(PlanarSpeed, 2f));
        animator.SetFloat(MotionSpeedId, PlanarSpeed > 0.05f ? Mathf.Min(PlanarSpeed / walkClipSpeed, maxPlaybackRate) : 1f);
        UpdateTorch(player);
        UpdateBoots();
    }

    // The walk clip's animation events. Boots are timed from speed instead (the clip is played well over its authored pace).
    private void OnFootstep(AnimationEvent e) { }
    private void OnLand(AnimationEvent e) { }

    /// <summary>
    /// Wanting to go somewhere but going nowhere for three seconds (wedged on a corner, a link it can't take):
    /// step back onto the NavMesh nearby and ask for the path again.
    /// </summary>
    private void CheckStuck()
    {
        bool trying = hasGoal && !Looking && !Crossing && agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance > agent.stoppingDistance + 0.5f;
        if (!trying || (transform.position - progressAt).sqrMagnitude > 0.25f) { progressAt = transform.position; progressTime = Time.time; return; }
        if (Time.time - progressTime < 3f) return;
        progressTime = Time.time;
        Unstuck++;
        Vector3 jiggle = Random.insideUnitSphere * 1.2f; jiggle.y = 0f;
        if (NavMesh.SamplePosition(transform.position + jiggle, out var hit, 2f, NavMesh.AllAreas)) agent.Warp(hit.position);
        agent.SetDestination(goal);
    }

    private void Face(Vector3 point, float degreesPerSecond)
    {
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), degreesPerSecond * Time.deltaTime);
    }

    private void UpdateTorch(PlayerStealth player)
    {
        if (torch == null || !torch.enabled) return;
        Quaternion aim;
        if (Senses != null && Senses.CanSeePlayer && player != null)
            aim = Quaternion.LookRotation(player.transform.position + Vector3.up - torch.transform.position);
        else
        {
            float sweep = Mathf.Sin(Time.time * Mathf.PI * 2f / torchSweepPeriod + GetInstanceID()) * torchSweepDegrees;
            aim = transform.rotation * Quaternion.Euler(14f, sweep, 0f);
        }
        torch.transform.rotation = Quaternion.RotateTowards(torch.transform.rotation, aim, 160f * Time.deltaTime);
    }

    /// <summary>Boots on wet ground, a step at a time: heard behind the player, in and out of range.</summary>
    private void UpdateBoots()
    {
        if (boots == null || bootClips.Length == 0 || PlanarSpeed < 0.4f || Time.time < nextStep) return;
        nextStep = Time.time + Mathf.Clamp(1.05f / Mathf.Sqrt(PlanarSpeed), 0.26f, 0.75f);
        boots.pitch = Random.Range(0.9f, 1.08f);
        boots.PlayOneShot(bootClips[Random.Range(0, bootClips.Length)], Mathf.Lerp(0.55f, 1f, PlanarSpeed / 7f));
    }

    /// <summary>A NavMesh link: vault (a short, arcing hop), climb (up a ladder) or drop, at a hunter's pace.</summary>
    private IEnumerator Cross()
    {
        Crossing = true;
        var data = agent.currentOffMeshLinkData;
        Vector3 a = transform.position, b = data.endPos;
        float dy = b.y - a.y;
        bool climb = dy > 1.5f, drop = dy < -1.5f;
        // Something low overhead (the washing line): duck through it rather than hop.
        bool duck = !climb && !drop && Physics.Raycast((a + b) * 0.5f + Vector3.up * 0.3f, Vector3.up, 1.6f, ~((1 << 1) | (1 << 2)), QueryTriggerInteraction.Ignore);
        float duration = climb ? dy / climbMetresPerSecond : drop ? dropSeconds : vaultSeconds;
        Vector3 flat = b - a; flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);
        for (float e = 0f; e < duration; e += Time.deltaTime)
        {
            if (StealthDirector.GuardsFrozen) { yield return null; e -= Time.deltaTime; continue; }
            float k = e / duration;
            Vector3 p;
            if (climb) p = k < 0.85f ? new Vector3(a.x, Mathf.Lerp(a.y, b.y, k / 0.85f), a.z) : Vector3.Lerp(new Vector3(a.x, b.y, a.z), b, (k - 0.85f) / 0.15f);
            else if (drop) p = Vector3.Lerp(a, b, k * k);
            else p = Vector3.Lerp(a, b, k) + (duck ? Vector3.zero : Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.3f);
            transform.position = p;
            yield return null;
        }
        transform.position = b;
        agent.CompleteOffMeshLink();
        Crossing = false;
    }
}
