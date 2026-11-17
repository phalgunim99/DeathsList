using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// A guard's senses and reactions, layered on PrisonCharacter. All numbers live in StealthTuning.
///
/// Vision: an elliptical cone (viewAngle wide, verticalViewAngle tall) from eye height, out to viewRange
/// (darkZoneRange while the player is hidden), scaled by the player's profile. Line of sight is a linecast to
/// the player's head or chest: walls, doors and props block it; railings, netting, fences and glass
/// (SightOccluder) only reduce visibility. The centre of the cone counts more than its edges.
/// Checks are staggered (sightCheckInterval) and skipped entirely when the player is out of range.
///
/// Awareness: 0..1, rises while seen (fast up close, slow at range, scaled by profile, focal weight and
/// visibility), decays when not (slowly while investigating or searching). Crossing investigateThreshold
/// makes the guard stop, turn to the last known position (where they last saw the player), walk there and
/// look in a few directions, then resume. Reaching caughtThreshold reports to the StealthDirector.
/// Hearing: a noise whose radius reaches the guard sends them to search where it came from.
/// </summary>
[RequireComponent(typeof(PrisonCharacter))]
public class GuardPerception : MonoBehaviour
{
    public enum State { Patrol, Investigating, Searching, Caught }
    private enum Phase { Turning, Walking, Looking }

    [SerializeField] private StealthTuning tuning;

    public static readonly List<GuardPerception> All = new List<GuardPerception>();
    /// <summary>Sight points raycast since the counter was last reset (for the debug readout).</summary>
    public static int LineOfSightChecks;

    public float Awareness { get; private set; }
    public bool CanSeePlayer { get; private set; }
    /// <summary>0..1 after partial occluders (railings, netting) on the best sight ray.</summary>
    public float Visibility { get; private set; }
    /// <summary>1 at the centre of the cone, peripheralMultiplier at its edge.</summary>
    public float FocalWeight { get; private set; }
    public float SightDistance { get; private set; }
    public State CurrentState { get; private set; } = State.Patrol;
    /// <summary>Where the guard last saw the player. Not updated while the player is out of sight.</summary>
    public Vector3 LastKnownPosition { get; private set; }
    public float LastSeenTime { get; private set; } = -100f;
    public bool Alerted { get; private set; }
    public StealthTuning Tuning { get => tuning; set => tuning = value; }

    private static readonly RaycastHit[] partialHits = new RaycastHit[16];
    private static readonly HashSet<SightOccluder> crossed = new HashSet<SightOccluder>();

    private PrisonCharacter body;
    private Phase phase;
    private float timer;
    private Vector3 target;
    private float lookBaseYaw;
    private float nextCheck;
    private float previousAwareness;

    private void Awake()
    {
        body = GetComponent<PrisonCharacter>();
        nextCheck = Random.value * 0.1f;   // stagger guards across frames
    }

    private void OnEnable()
    {
        All.Add(this);
        NoiseSystem.NoiseEmitted += OnNoise;
    }

    private void OnDisable()
    {
        All.Remove(this);
        NoiseSystem.NoiseEmitted -= OnNoise;
    }

    private Vector3 Eye => transform.position + Vector3.up * (tuning != null ? tuning.eyeHeight : 1.65f);

    /// <summary>Sight range against the current player, after dark zone and profile.</summary>
    public float EffectiveRange(PlayerStealth player) =>
        (player != null && player.IsHidden ? tuning.darkZoneRange : tuning.viewRange) * (player != null ? player.Profile : 1f);

    private void Update()
    {
        if (tuning == null || StealthDirector.GuardsFrozen) return;
        var t = tuning;
        var player = PlayerStealth.Active;
        float dt = Time.deltaTime;

        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + t.sightCheckInterval;
            CheckSight(player);
        }

        previousAwareness = Awareness;
        if (CanSeePlayer && player != null)
        {
            float range = Mathf.Max(EffectiveRange(player), t.closeDistance + 0.01f);
            float k = Mathf.InverseLerp(t.closeDistance, range, SightDistance);
            float rate = Mathf.Lerp(1f / t.secondsToCatchClose, 1f / t.secondsToCatchAtMaxRange, k)
                         * player.Profile * FocalWeight * Visibility;
            Awareness = Mathf.Min(t.caughtThreshold, Awareness + rate * dt);
        }
        else if (CurrentState != State.Caught)
        {
            float decay = CurrentState == State.Patrol ? t.decayPerSecond : t.searchDecayPerSecond;
            Awareness = Mathf.Max(0f, Awareness - decay * dt);
        }

        if (CurrentState != State.Caught && Awareness >= t.caughtThreshold)
        {
            if (StealthDirector.Instance != null) StealthDirector.Instance.ReportFullAwareness(this);
            else EnterCaught();
        }
        else if (CurrentState == State.Patrol || CurrentState == State.Searching)
        {
            // Investigate when crossing the threshold, or when seen again while already above it.
            bool crossedUp = previousAwareness < t.investigateThreshold && Awareness >= t.investigateThreshold;
            if (crossedUp || (CanSeePlayer && Awareness >= t.investigateThreshold)) BeginInvestigation(LastKnownPosition, false);
        }

        switch (CurrentState)
        {
            case State.Investigating: TickInvestigating(t, player); break;
            case State.Searching: TickSearching(t); break;
            case State.Caught: if (CanSeePlayer && player != null) body.Face(player.transform.position, t.turnSpeed); else body.Face(LastKnownPosition, t.turnSpeed); break;
        }
    }

    // ---------------------------------------------------------------- vision

    private void CheckSight(PlayerStealth player)
    {
        CanSeePlayer = false;
        Visibility = 0f;
        if (player == null || player.IsDead) return;
        var t = tuning;
        float range = EffectiveRange(player);
        Vector3 eye = Eye;
        // Cheap reject: no raycasts unless the player is roughly within range.
        float reach = range + t.sightCheckMargin;
        if ((player.transform.position + Vector3.up - eye).sqrMagnitude > reach * reach) return;

        float best = 0f;
        foreach (var p in player.SightPoints)
        {
            Vector3 to = p - eye;
            float d = to.magnitude;
            if (d > range) continue;
            float e = ConeFraction(to);
            if (e > 1f) continue;
            LineOfSightChecks++;
            if (Physics.Linecast(eye, p, out var hit, t.sightBlockers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(player.transform)) continue;
            float vis = Transmission(eye, to, d);
            if (vis < t.minVisibility) continue;
            float focal = Mathf.Lerp(1f, t.peripheralMultiplier, Mathf.Pow(e, t.focalExponent));
            float score = vis * focal;
            if (score <= best) continue;
            best = score;
            Visibility = vis;
            FocalWeight = focal;
            SightDistance = d;
        }
        if (best <= 0f) return;
        CanSeePlayer = true;
        LastKnownPosition = player.transform.position;
        LastSeenTime = Time.time;
    }

    /// <summary>0 at the centre of the cone, 1 at its elliptical edge, above 1 outside.</summary>
    private float ConeFraction(Vector3 toTarget)
    {
        Vector3 local = transform.InverseTransformDirection(toTarget);
        float flat = Mathf.Sqrt(local.x * local.x + local.z * local.z);
        float h = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        float v = Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg;
        float hx = h / (tuning.viewAngle * 0.5f), vy = v / (tuning.verticalViewAngle * 0.5f);
        return Mathf.Sqrt(hx * hx + vy * vy);
    }

    /// <summary>Product of the transmissions of every partial occluder the ray crosses.</summary>
    private float Transmission(Vector3 eye, Vector3 to, float distance)
    {
        int n = Physics.RaycastNonAlloc(eye, to / distance, partialHits, distance, tuning.partialOccluders, QueryTriggerInteraction.Collide);
        if (n == 0) return 1f;
        crossed.Clear();
        float vis = 1f;
        for (int i = 0; i < n; i++)
        {
            var occ = partialHits[i].collider.GetComponentInParent<SightOccluder>();
            if (occ != null && crossed.Add(occ)) vis *= tuning.Transmission(occ.kind);
        }
        return vis;
    }

    // ---------------------------------------------------------------- investigating

    private void BeginInvestigation(Vector3 position, bool alerted)
    {
        CurrentState = State.Investigating;
        Alerted = alerted;
        target = position;
        phase = Phase.Turning;
        timer = 0f;
        body.Hold();
    }

    /// <summary>Raised by another guard's catch: awareness up to the given level, converge on the position.</summary>
    public bool ReceiveAlert(Vector3 position, float awareness)
    {
        if (CurrentState == State.Caught) return false;
        Awareness = Mathf.Max(Awareness, awareness);
        LastKnownPosition = position;
        BeginInvestigation(position, true);
        return true;
    }

    private void TickInvestigating(StealthTuning t, PlayerStealth player)
    {
        if (CanSeePlayer && player != null)
        {
            // Hold and track while the player is in sight; the target becomes where they were last seen.
            body.Hold();
            body.Face(player.transform.position, t.turnSpeed);
            target = LastKnownPosition;
            phase = Phase.Turning;
            return;
        }
        float speed = Alerted ? t.alertWalkSpeed : t.investigateWalkSpeed;
        TickGoAndLook(t, speed, t.investigateSeconds);
    }

    // ---------------------------------------------------------------- hearing

    private void OnNoise(NoiseEvent e)
    {
        if (tuning == null || StealthDirector.GuardsFrozen) return;
        if (CurrentState == State.Caught || CurrentState == State.Investigating) return;
        if (Vector3.Distance(e.position, transform.position) > e.radius * tuning.hearingSensitivity) return;
        CurrentState = State.Searching;
        Alerted = false;
        target = e.position;
        phase = Phase.Turning;
        timer = 0f;
        body.Hold();
    }

    private void TickSearching(StealthTuning t) => TickGoAndLook(t, t.searchWalkSpeed, t.searchLookSeconds);

    /// <summary>Turn to the target, walk there if it's on this floor, look in a few directions, resume.</summary>
    private void TickGoAndLook(StealthTuning t, float speed, float lookSeconds)
    {
        switch (phase)
        {
            case Phase.Turning:
                if (body.Face(target, t.turnSpeed))
                {
                    if (Mathf.Abs(target.y - transform.position.y) <= t.maxFloorDifference) { body.MoveTo(target, speed); phase = Phase.Walking; }
                    else StartLooking();
                }
                break;
            case Phase.Walking:
                if (body.OverrideArrived) StartLooking();
                break;
            case Phase.Looking:
                timer += Time.deltaTime;
                int count = Mathf.Max(1, t.searchLookDirections);
                int index = Mathf.Min(count - 1, Mathf.FloorToInt(timer / (lookSeconds / count)));
                body.SetYaw(Mathf.MoveTowardsAngle(transform.eulerAngles.y, lookBaseYaw + LookOffset(index, t.searchLookSpread), t.turnSpeed * Time.deltaTime));
                if (timer >= lookSeconds) Resume();
                break;
        }
    }

    /// <summary>Ahead, then one side, then the other (then half-way variants).</summary>
    private static float LookOffset(int i, float spread) => i switch
    {
        0 => 0f,
        1 => spread,
        2 => -spread,
        3 => spread * 0.5f,
        _ => -spread * 0.5f,
    };

    private void StartLooking()
    {
        phase = Phase.Looking;
        timer = 0f;
        lookBaseYaw = transform.eulerAngles.y;
        body.Hold();
    }

    private void Resume()
    {
        CurrentState = State.Patrol;
        Alerted = false;
        body.ReleaseOverride();
    }

    // ---------------------------------------------------------------- caught (driven by StealthDirector)

    public void EnterCaught()
    {
        CurrentState = State.Caught;
        body.Hold();
    }

    public void EndCaught()
    {
        Awareness = tuning != null ? tuning.awarenessAfterCatch : 0f;
        Resume();
    }

    /// <summary>
    /// A fresh patrol after the player respawns: no awareness, no memory of where the player was, not alerted,
    /// back on the patrol route. Unlike EndCaught this applies to every guard, not just the catcher.
    /// </summary>
    public void ResetAwareness()
    {
        Awareness = 0f;
        previousAwareness = 0f;
        CanSeePlayer = false;
        Visibility = 0f;
        LastSeenTime = -100f;
        if (CurrentState != State.Patrol || Alerted) Resume();
    }

    // ---------------------------------------------------------------- debug drawing

    /// <summary>Green at 0, amber at the investigate threshold, red when caught.</summary>
    public static Color AwarenessColour(float a, float investigate)
    {
        var green = new Color(0.2f, 0.85f, 0.3f);
        var amber = new Color(1f, 0.7f, 0.1f);
        var red = new Color(1f, 0.15f, 0.1f);
        return a < investigate ? Color.Lerp(green, amber, a / Mathf.Max(0.01f, investigate))
                               : Color.Lerp(amber, red, (a - investigate) / Mathf.Max(0.01f, 1f - investigate));
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (tuning == null) return;
        var player = Application.isPlaying ? PlayerStealth.Active : null;
        float range = player != null ? EffectiveRange(player) : tuning.viewRange;
        Vector3 eye = Eye;
        var c = AwarenessColour(Awareness, tuning.investigateThreshold);
        float hHalf = tuning.viewAngle * 0.5f, vHalf = tuning.verticalViewAngle * 0.5f;

        // Horizontal cone (filled), vertical extent (outline), and the reduced dark-zone range.
        Vector3 from = Quaternion.AngleAxis(-hHalf, Vector3.up) * transform.forward;
        Handles.color = new Color(c.r, c.g, c.b, 0.1f + 0.25f * Awareness);
        Handles.DrawSolidArc(eye, Vector3.up, from, tuning.viewAngle, range);
        Handles.color = c;
        Handles.DrawWireArc(eye, Vector3.up, from, tuning.viewAngle, range);
        Handles.DrawLine(eye, eye + from * range);
        Handles.DrawLine(eye, eye + Quaternion.AngleAxis(tuning.viewAngle, Vector3.up) * from * range);
        Vector3 vFrom = Quaternion.AngleAxis(-vHalf, transform.right) * transform.forward;
        Handles.DrawWireArc(eye, transform.right, vFrom, tuning.verticalViewAngle, range);
        Handles.DrawLine(eye, eye + vFrom * range);
        Handles.DrawLine(eye, eye + Quaternion.AngleAxis(tuning.verticalViewAngle, transform.right) * vFrom * range);
        // Focal zone: where the rise is still above half strength.
        float focalHalf = hHalf * Mathf.Pow(0.5f / Mathf.Max(0.01f, 1f - tuning.peripheralMultiplier), 1f / Mathf.Max(0.01f, tuning.focalExponent));
        Handles.color = new Color(c.r, c.g, c.b, 0.6f);
        Handles.DrawWireArc(eye, Vector3.up, Quaternion.AngleAxis(-focalHalf, Vector3.up) * transform.forward, focalHalf * 2f, range * 0.6f);
        Handles.color = new Color(c.r, c.g, c.b, 0.45f);
        Handles.DrawWireArc(eye, Vector3.up, from, tuning.viewAngle, tuning.darkZoneRange);

        if (!Application.isPlaying) return;
        if (CanSeePlayer && player != null)
        {
            Handles.color = c;
            Handles.DrawDottedLine(eye, player.SightPoints[0], 3f);
        }
        if (CurrentState != State.Patrol)
        {
            Handles.color = CurrentState == State.Searching ? new Color(0.4f, 0.8f, 1f) : new Color(1f, 0.7f, 0.1f);
            Handles.DrawWireDisc(target + Vector3.up * 0.05f, Vector3.up, 0.45f);
            Handles.DrawDottedLine(transform.position + Vector3.up * 0.1f, target + Vector3.up * 0.1f, 4f);
        }
        Handles.Label(transform.position + Vector3.up * 2.2f, $"{CurrentState}{(Alerted ? " (alerted)" : "")} {Awareness:0.00}");
    }
#endif
}
