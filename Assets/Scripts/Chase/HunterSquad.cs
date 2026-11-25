using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>
/// The four of them: what they know and where each goes, wave by wave. Detection is the prison guards' own
/// (GuardPerception: cone, awareness, hearing, dark zones), which here only decides whether he is seen; being
/// seen brings them running, and contact is death (the ChaseDirector checks that). They never shout; they whistle.
///
///   Intro      - one of them looks straight at him, walks, then runs.
///   Flight     - three in direct pursuit: they know where he is.
///   Hunt       - line of sight broken: one to where he was, one ahead, one behind; then the dark places near there,
///                unchecked ones first.
///   Flushed    - they find him again (direct pursuit), and the fourth appears ahead, cutting off the way on.
///   SecondHunt - torches on; four of them; checks quicker.
///   Squeeze    - two pairs working through the hiding places methodically.
///   Leave      - sirens: they stop, look at each other, walk away.
/// Hiding is never safe for long: staying in one dark zone past the wave's limit (25 s, then 15, then 10) brings
/// them all to it, and they walk right in. A hunter within 6 m who can't see him slows to a careful step and flicks
/// a torch on: the cue to break and run.
/// </summary>
public class HunterSquad : MonoBehaviour
{
    public enum Phase { Hold, Intro, Flight, Hunt, Flushed, SecondHunt, Squeeze, Leave }

    [Serializable]
    public class Profile
    {
        public bool torches;
        [Tooltip("Seconds he can stay in one dark zone before they all converge on it.")]
        public float zoneStayLimit = 25f;
        public float lookIntoSeconds = 2.4f;
        public float searchSpeed = 2.6f;
        public float checkSpeed = 2.2f;
        public float standOff = 1.9f;
        [Tooltip("Work as pairs (leader looks in, partner covers).")]
        public bool pairs;
        [Tooltip("A checked hiding place is worth checking again after this long.")]
        public float recheckAfter = 40f;
        [Tooltip("No one within closeRange of him for this long: they get a rough fix on him (a sound, a glimpse) and close in. Caps how long any place stays quiet.")]
        public float leashSeconds = 18f;
    }

    [SerializeField] private HunterBrain[] hunters = new HunterBrain[0];
    [SerializeField] private StealthTuning tuning;
    [SerializeField] private StealthTuning torchTuning;
    [Tooltip("The corridor's centre line, start to end. Used to place 'ahead' and 'behind'.")]
    [SerializeField] private Vector3[] route = new Vector3[0];

    [Header("Speeds (player: walk 3, jog when spent 3.4, sprint 6.5)")]
    [SerializeField] private float approachWalk = 1.3f;
    [SerializeField] private float approachRun = 2.8f;
    [SerializeField] private float runSpeed = 5.6f;
    [SerializeField] private float sprintSpeed = 6.3f;
    [SerializeField] private float leaveSpeed = 1.3f;
    [Tooltip("Flight: having lost sight and sound of him, they jog on his way at this pace (his walk is 3).")]
    [SerializeField] private float searchJog = 4f;
    [Tooltip("Flushed: the fourth walks at him this long after appearing, before running.")]
    [SerializeField] private float appearWalkSeconds = 6f;
    private HunterBrain appeared;
    private float appearedAt = -100f;
    [Tooltip("Flushed: they know where he is for this long (they have found him), then only what they see and hear.")]
    [SerializeField] private float flushedKnownSeconds = 4f;
    [SerializeField] private float flushRefixSeconds = 5f;
    private float phaseAt;
    [Tooltip("Hunt waves: how close one of them must be for him to count as pressed (see Profile.leashSeconds).")]
    [SerializeField] private float leashRange = 12f;
    [SerializeField] private float leashScatter = 6f;
    private float lastPressed;
    /// <summary>Times the leash has given them a fix this run (for playtesting).</summary>
    public int Leashed { get; private set; }
    [SerializeField] private float sprintDistance = 14f;

    [Header("Waves")]
    [SerializeField] private Profile hunt = new Profile { torches = false, zoneStayLimit = 25f, lookIntoSeconds = 2.4f, searchSpeed = 2.6f, checkSpeed = 2.2f, standOff = 1.9f, recheckAfter = 40f, leashSeconds = 12f };
    [SerializeField] private Profile secondHunt = new Profile { torches = true, zoneStayLimit = 15f, lookIntoSeconds = 1.5f, searchSpeed = 3.2f, checkSpeed = 2.8f, standOff = 2.4f, recheckAfter = 25f, leashSeconds = 10f };
    [SerializeField] private Profile squeeze = new Profile { torches = true, zoneStayLimit = 10f, lookIntoSeconds = 1.2f, searchSpeed = 3.4f, checkSpeed = 3.0f, standOff = 2.4f, pairs = true, recheckAfter = 15f, leashSeconds = 4f };

    [Header("Searching")]
    [SerializeField] private float zoneSearchRadius = 26f;
    [SerializeField] private float lookAroundSeconds = 2.5f;
    [SerializeField] private float pursuitMemory = 2.5f;
    [Tooltip("Within this distance, not seeing him: careful steps and a torch (the cue to run).")]
    [SerializeField] private float cueDistance = 6f;

    public Phase CurrentPhase { get; private set; } = Phase.Hold;
    public Vector3 LastKnown { get; private set; }
    public float LastKnownTime { get; private set; } = -100f;
    public bool AnyoneSees { get; private set; }
    public bool Converging { get; private set; }
    public IReadOnlyList<HunterBrain> Hunters => hunters;
    /// <summary>Raised when they start converging on the dark zone he has stayed in too long.</summary>
    public static event Action<StealthZone> ConvergedOn;

    private enum Job { None, Go, LookAround, ToZone, LookInto, Sweep, Leaving, Gone }
    private class Task { public Job job; public Vector3 point; public StealthZone zone; public int sweepDir = 1; public float pace; }

    private readonly Dictionary<HunterBrain, Task> tasks = new Dictionary<HunterBrain, Task>();
    private readonly Dictionary<StealthZone, float> checkedAt = new Dictionary<StealthZone, float>();
    private readonly HashSet<StealthZone> claimed = new HashSet<StealthZone>();
    private readonly List<HunterBrain> active = new List<HunterBrain>();
    private float[] routeLength;
    private float leaveStart;
    private StealthZone dwellZone;
    private float dwellSince;
    private bool sawLastFrame;
    private float nextWhistle;
    private NavMeshPath pathProbe;   // created in Awake: one made in a field initializer has no native path

    private void Awake()
    {
        pathProbe = new NavMeshPath();
        foreach (var h in hunters) tasks[h] = new Task();
        routeLength = new float[route.Length];
        for (int i = 1; i < route.Length; i++) routeLength[i] = routeLength[i - 1] + Vector3.Distance(route[i - 1], route[i]);
    }

    private void OnEnable() => NoiseSystem.NoiseEmitted += OnNoise;
    private void OnDisable() => NoiseSystem.NoiseEmitted -= OnNoise;

    private Profile CurrentProfile => CurrentPhase == Phase.Squeeze ? squeeze : CurrentPhase == Phase.SecondHunt ? secondHunt : hunt;
    private bool Hunting => CurrentPhase == Phase.Hunt || CurrentPhase == Phase.SecondHunt || CurrentPhase == Phase.Squeeze;
    private bool Chasing => CurrentPhase == Phase.Flight || CurrentPhase == Phase.Flushed;

    // ---------------------------------------------------------------- control (from the ChaseDirector)

    public void SetPhase(Phase phase)
    {
        if (phase == CurrentPhase) return;
        CurrentPhase = phase;
        phaseAt = Time.time;
        bool torches = Hunting && CurrentProfile.torches;
        bool senses = phase >= Phase.Flight && phase <= Phase.Squeeze;
        foreach (var h in hunters)
        {
            h.SetTorch(torches);
            h.SetCue(false);
            if (h.Senses != null)
            {
                h.Senses.Tuning = torches && torchTuning != null ? torchTuning : tuning;
                if (!senses) h.Senses.ResetAwareness();
                h.Senses.enabled = senses;
            }
            tasks[h].job = Job.None;
        }
        claimed.Clear();
        byRole = new HunterBrain[0];
        Converging = false;
        if (phase == Phase.Leave) BeginLeaving();
        else if (phase > Phase.Intro) WhistleFromUnseen();
    }

    /// <summary>Puts them back (restart from a checkpoint): the first <paramref name="activeCount"/> at the positions, the rest gone.</summary>
    public void ResetTo(Vector3[] positions, Vector3 playerPosition, int activeCount)
    {
        for (int i = 0; i < hunters.Length; i++)
        {
            var h = hunters[i];
            bool on = i < activeCount;
            h.gameObject.SetActive(on);
            if (!on) continue;
            var p = i < positions.Length ? positions[i] : positions[positions.Length - 1];
            Vector3 face = playerPosition - p; face.y = 0f;
            h.Warp(p, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face).eulerAngles.y : 0f);
            if (h.Senses != null) h.Senses.ResetAwareness();
            h.SetCue(false);
            tasks[h].job = Job.None;
        }
        checkedAt.Clear();
        claimed.Clear();
        byRole = new HunterBrain[0];
        dwellZone = null;
        LastKnown = playerPosition;
        LastKnownTime = Time.time;
    }

    /// <summary>The first of them walks at him, then runs. Without a word.</summary>
    public void Approach(Vector3 playerPosition, bool run)
    {
        if (hunters.Length > 0) hunters[0].GoTo(playerPosition, run ? approachRun : approachWalk);
    }

    /// <summary>One of them appears (the fourth, ahead of him on the route when he is flushed).</summary>
    public void Appear(int index, float routeAhead, Vector3 playerPosition)
    {
        if (index >= hunters.Length) return;
        var h = hunters[index];
        Vector3 at = RoutePoint(RouteDistance(playerPosition) + routeAhead);
        if (Vector3.Distance(at, playerPosition) < 12f) at = RoutePoint(RouteDistance(playerPosition) - routeAhead);
        h.gameObject.SetActive(true);
        Vector3 face = playerPosition - at; face.y = 0f;
        h.Warp(at, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face).eulerAngles.y : 0f);
        h.SetTorch(CurrentPhase >= Phase.SecondHunt);
        if (h.Senses != null) { h.Senses.enabled = true; h.Senses.Tuning = tuning; }
        tasks[h].job = Job.None;
        appeared = h;
        appearedAt = Time.time;
        h.Whistle();
    }

    // ---------------------------------------------------------------- knowledge

    private void Learn(Vector3 position)
    {
        foreach (var t in tasks.Values) t.pace = 0f;
        bool moved = (position - LastKnown).sqrMagnitude > 9f;
        LastKnown = position;
        LastKnownTime = Time.time;
        if (!moved) return;
        claimed.Clear();
        byRole = new HunterBrain[0];
        foreach (var t in tasks.Values) if (t.job != Job.Leaving && t.job != Job.Gone) t.job = Job.None;
    }

    private void OnNoise(NoiseEvent e)
    {
        if (!Hunting && CurrentPhase != Phase.Flight) return;
        float sensitivity = tuning != null ? tuning.hearingSensitivity : 1f;
        foreach (var h in hunters)
            if (h.isActiveAndEnabled && Vector3.Distance(e.position, h.transform.position) <= e.radius * sensitivity)
            {
                Learn(e.position);
                if (Hunting) WhistleFromUnseen();
                return;
            }
    }

    /// <summary>A short low whistle, from one he probably can't see (behind him, or out of view).</summary>
    private void WhistleFromUnseen()
    {
        if (Time.time < nextWhistle) return;
        nextWhistle = Time.time + 3f;
        var cam = Camera.main;
        HunterBrain pick = null;
        foreach (var h in hunters)
        {
            if (!h.isActiveAndEnabled) continue;
            pick ??= h;
            if (cam != null && Vector3.Dot(cam.transform.forward, (h.transform.position - cam.transform.position).normalized) < 0.3f) { pick = h; break; }
        }
        if (pick != null) pick.Whistle();
    }

    // ---------------------------------------------------------------- per frame

    private void Update()
    {
        var player = PlayerStealth.Active;
        if (player == null || CurrentPhase == Phase.Hold || CurrentPhase == Phase.Intro) return;

        active.Clear();
        foreach (var h in hunters) if (h.isActiveAndEnabled) active.Add(h);

        AnyoneSees = false;
        foreach (var h in active)
            if (h.Senses != null && h.Senses.enabled && h.Senses.CanSeePlayer)
            {
                AnyoneSees = true;
                LastKnown = h.Senses.LastKnownPosition;
                LastKnownTime = Time.time;
            }
        if (AnyoneSees && !sawLastFrame && Hunting) WhistleFromUnseen();   // "there": one whistle, no shouting
        sawLastFrame = AnyoneSees;

        // The close cue: near him, not seeing him.
        Vector3 pp = player.transform.position;
        foreach (var h in active)
            h.SetCue(Hunting && Vector3.Distance(h.transform.position, pp) < cueDistance && !(h.Senses != null && h.Senses.CanSeePlayer));

        if (Chasing) TickChase(player);
        else if (Hunting) TickSearch(player, CurrentProfile);
        else if (CurrentPhase == Phase.Leave) TickLeave(player);
    }

    /// <summary>
    /// Flight: they run at what they can see and hear of him. Sprinting is loud (they hear it well beyond sight), so
    /// while he runs flat out they stay on him; out of sight and quiet, they run on along the way he was going.
    /// Flushed: they have found him, and know where he is for the first few seconds; then as in the flight.
    /// </summary>
    private void TickChase(PlayerStealth player)
    {
        Vector3 p = player.transform.position;
        // Flushed: they have found him. They know where he is at first, and find him again whenever he has been
        // out of their sight and hearing for flushRefixSeconds; he gets a breath, not a hiding place.
        if (CurrentPhase == Phase.Flushed && (Time.time - phaseAt < flushedKnownSeconds || Time.time - LastKnownTime > flushRefixSeconds))
        {
            if (Time.time - phaseAt >= flushedKnownSeconds) WhistleFromUnseen();
            LastKnown = p;
            LastKnownTime = Time.time;
        }
        float stale = Time.time - LastKnownTime;
        foreach (var h in active)
        {
            float d = Vector3.Distance(h.transform.position, p);
            bool sees = h.Senses != null && h.Senses.CanSeePlayer;
            bool sprint = sees || (d < sprintDistance && stale < 1f);
            // The fourth, just appeared ahead: he walks at Adrian first, unhurried, so he is seen and read; then runs.
            if (h == appeared && Time.time - appearedAt < appearWalkSeconds && d > 6f) { h.GoTo(PursuitPoint(h), approachWalk + 0.3f); continue; }
            // Lost him (out of sight and quiet for a few seconds): on along his way at a searching jog, not a run.
            bool lost = stale >= 3f;
            Vector3 target = lost ? Reachable(h, RoutePoint(RouteDistance(LastKnown) + 18f)) : PursuitPoint(h);
            h.GoTo(target, sprint ? sprintSpeed : lost ? searchJog : runSpeed);
        }
    }

    private void TickSearch(PlayerStealth player, Profile prof)
    {
        // The leash: nobody near him for too long and they get a rough fix (within leashScatter) and close on it.
        Vector3 me = player.transform.position;
        bool pressed = AnyoneSees;
        foreach (var h in active) if (Vector3.Distance(h.transform.position, me) < leashRange) { pressed = true; break; }
        if (pressed || Time.time - phaseAt < 1f) lastPressed = Time.time;
        else if (Time.time - lastPressed > prof.leashSeconds)
        {
            Vector2 r = Random.insideUnitCircle * leashScatter;
            Vector3 guess = me + new Vector3(r.x, 0f, r.y);
            if (UnityEngine.AI.NavMesh.SamplePosition(guess, out var nh, 3f, UnityEngine.AI.NavMesh.AllAreas)) guess = nh.position;
            Learn(guess);
            WhistleFromUnseen();
            lastPressed = Time.time;
            Leashed++;
            // The nearest of them goes to the spot itself, briskly; the rest carry on with the places around it.
            HunterBrain go = null; float gd = float.MaxValue;
            foreach (var h in active) { float dd = Vector3.Distance(h.transform.position, guess); if (dd < gd) { gd = dd; go = h; } }
            if (go != null)
            {
                var gt = tasks[go];
                if (gt.zone != null) claimed.Remove(gt.zone);
                gt.zone = null;
                gt.job = Job.Go;
                gt.point = Reachable(go, guess);
                gt.pace = gd > 30f ? Mathf.Max(searchJog, prof.searchSpeed + 1f) : prof.searchSpeed + 1f;
                go.GoTo(gt.point, prof.searchSpeed + 1f);
            }
        }

        // Seen just now, by anyone: everyone near enough runs at the spot.
        if (SeenWithin(pursuitMemory))
        {
            Converging = false;
            foreach (var h in active)
                if (Vector3.Distance(h.transform.position, LastKnown) < 45f) { var at = PursuitPoint(h); h.GoTo(at, sprintSpeed); tasks[h].job = Job.Go; tasks[h].point = at; }
            return;
        }

        // Stayed too long in one dark place: they all come to it, and walk right in.
        var zone = player.CurrentZone;
        if (zone != dwellZone) { dwellZone = zone; dwellSince = Time.time; Converging = false; }
        if (zone != null && Time.time - dwellSince > prof.zoneStayLimit)
        {
            if (!Converging) { Converging = true; Learn(zone.transform.position); WhistleFromUnseen(); ConvergedOn?.Invoke(zone); }
            foreach (var h in active)
            {
                var at = Reachable(h, zone.transform.position);
                h.GoTo(at, prof.searchSpeed);
                tasks[h].job = Job.Go;
                tasks[h].point = at;
            }
            return;
        }
        if (Converging) { Converging = false; foreach (var h in active) tasks[h].job = Job.None; }

        float s = RouteDistance(LastKnown);
        RefreshRoles();
        for (int i = 0; i < byRole.Length; i++)
        {
            var h = byRole[i];   // role 0 leads (nearest the last sighting)
            var t = tasks[h];
            bool partner = prof.pairs && (i == 1 || i == 3);
            HunterBrain leader = partner ? byRole[i - 1] : null;
            bool sweeper = !prof.pairs && i == 3;
            switch (t.job)
            {
                case Job.None:
                    if (partner) { FollowPartner(h, leader, t, prof); break; }
                    if (sweeper) { t.job = Job.Sweep; t.point = Reachable(h, RoutePoint(s + 25f * t.sweepDir)); h.GoTo(t.point, prof.searchSpeed); break; }
                    if (prof.pairs) { NextZone(h, t, prof); break; }
                    t.job = Job.Go;
                    t.point = Reachable(h, OpeningPoint(i, s));
                    h.GoTo(t.point, prof.searchSpeed);
                    break;
                case Job.Go:
                    h.GoTo(t.point, Mathf.Max(t.pace, prof.searchSpeed));
                    if (h.Arrived) { h.LookAround(lookAroundSeconds); t.job = Job.LookAround; }
                    break;
                case Job.LookAround:
                    if (!h.Looking) { if (sweeper) t.job = Job.Sweep; else NextZone(h, t, prof); }
                    break;
                case Job.ToZone:
                    if (t.zone == null) { t.job = Job.None; break; }
                    h.GoTo(t.point, prof.checkSpeed);
                    if (h.Arrived || Vector3.Distance(h.transform.position, t.point) < 0.6f)
                    {
                        h.LookAt(t.zone.transform.position, prof.lookIntoSeconds);
                        t.job = Job.LookInto;
                    }
                    break;
                case Job.LookInto:
                    if (partner) { FollowPartner(h, leader, t, prof); break; }
                    if (!h.Looking)
                    {
                        if (t.zone != null) { checkedAt[t.zone] = Time.time; claimed.Remove(t.zone); }
                        NextZone(h, t, prof);
                    }
                    break;
                case Job.Sweep:
                    h.GoTo(t.point, prof.searchSpeed);
                    if (h.Arrived)
                    {
                        t.sweepDir = -t.sweepDir;
                        t.point = Reachable(h, RoutePoint(s + (t.sweepDir > 0 ? 25f : -18f)));
                        h.LookAround(lookAroundSeconds * 0.7f);
                        t.job = Job.LookAround;
                    }
                    break;
            }
        }
    }

    private bool SeenWithin(float seconds)
    {
        foreach (var h in active)
            if (h.Senses != null && h.Senses.enabled && Time.time - h.Senses.LastSeenTime < seconds) return true;
        return false;
    }

    private HunterBrain[] byRole = new HunterBrain[0];
    private Vector3 rolesFor;

    /// <summary>
    /// Roles go by distance to the last known position, so the leader (or the pairs' leaders) are the nearest and a
    /// hunter left far behind becomes the sweeper. Re-sorted when the knowledge moves or the phase changes.
    /// </summary>
    private void RefreshRoles()
    {
        if (byRole.Length == active.Count && (rolesFor - LastKnown).sqrMagnitude < 9f) return;
        rolesFor = LastKnown;
        byRole = active.ToArray();
        Array.Sort(byRole, (a, b) => Vector3.Distance(a.transform.position, LastKnown).CompareTo(Vector3.Distance(b.transform.position, LastKnown)));
    }

    /// <summary>Hunt opening moves: one to the last known position, one ahead of it, one behind.</summary>
    private Vector3 OpeningPoint(int i, float s) => i == 0 ? LastKnown : RoutePoint(s + (i == 1 ? 16f : -12f));

    /// <summary>The partner keeps a couple of metres off the leader's shoulder and looks where the leader looks.</summary>
    private void FollowPartner(HunterBrain h, HunterBrain leader, Task t, Profile prof)
    {
        if (leader == null) { NextZone(h, t, prof); return; }
        var lt = tasks[leader];
        Vector3 spot = leader.transform.position + leader.transform.right * 1.8f - leader.transform.forward * 1.2f;
        if (lt.job == Job.LookInto && lt.zone != null)
        {
            if (Vector3.Distance(h.transform.position, spot) > 1f) h.GoTo(spot, prof.checkSpeed);
            else if (!h.Looking) h.LookAt(lt.zone.transform.position, prof.lookIntoSeconds);
        }
        else h.GoTo(spot, Vector3.Distance(h.transform.position, spot) > 6f ? prof.searchSpeed : prof.checkSpeed);
        t.job = Job.LookInto;
    }

    /// <summary>
    /// Claim the best dark zone near the last known position and go to look into it: unchecked ones first, then
    /// ones not checked for a while, nearest the last sighting.
    /// </summary>
    private void NextZone(HunterBrain h, Task t, Profile prof)
    {
        t.pace = 0f;
        StealthZone best = null;
        float bestScore = float.MaxValue;
        foreach (var z in StealthZone.Active)
        {
            if (claimed.Contains(z)) continue;
            bool done = checkedAt.TryGetValue(z, out float when) && Time.time - when < prof.recheckAfter;
            if (done) continue;
            float fromKnown = Vector3.Distance(z.transform.position, LastKnown);
            if (fromKnown > zoneSearchRadius) continue;
            float score = fromKnown + 0.5f * Vector3.Distance(z.transform.position, h.transform.position) + (checkedAt.ContainsKey(z) ? 20f : 0f);
            if (score < bestScore) { bestScore = score; best = z; }
        }
        if (best == null)
        {
            t.job = Job.Go;
            t.point = Reachable(h, RoutePoint(RouteDistance(LastKnown) + Random.Range(-20f, 26f)));
            h.GoTo(t.point, prof.searchSpeed);
            return;
        }
        claimed.Add(best);
        t.zone = best;
        t.point = StandOff(best.transform.position, h.transform.position, prof.standOff);
        t.job = Job.ToZone;
        h.GoTo(t.point, prof.checkSpeed);
    }

    // ---------------------------------------------------------------- where to stand

    private readonly Dictionary<HunterBrain, (Vector3 known, float at, Vector3 point)> pursuitCache = new Dictionary<HunterBrain, (Vector3, float, Vector3)>();

    private Vector3 PursuitPoint(HunterBrain h)
    {
        if (pursuitCache.TryGetValue(h, out var c) && (c.known - LastKnown).sqrMagnitude < 0.25f && Time.time - c.at < 1f) return c.point;
        var p = Reachable(h, LastKnown);
        pursuitCache[h] = (LastKnown, Time.time, p);
        return p;
    }

    /// <summary>A point the hunter can actually get to that stands at, or can see, <paramref name="target"/>.</summary>
    private Vector3 Reachable(HunterBrain h, Vector3 target)
    {
        Vector3 from = NavMesh.SamplePosition(h.transform.position, out var hs, 2f, NavMesh.AllAreas) ? hs.position : h.transform.position;
        if (NavMesh.SamplePosition(target, out var hit, 0.8f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - target.y) < 1.2f
            && NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, pathProbe) && pathProbe.status == NavMeshPathStatus.PathComplete)
            return hit.position;
        return StandOff(target + Vector3.up * 0.9f, h.transform.position, 1.5f);
    }

    /// <summary>
    /// Where to stand to look at a point: walkable, reachable, and with a clear line from a hunter's eyes (the player
    /// himself doesn't count as in the way). Rings of candidates; falls back to the nearest reachable point on that level.
    /// </summary>
    private Vector3 StandOff(Vector3 c, Vector3 from, float distance)
    {
        if (NavMesh.SamplePosition(from, out var src, 2f, NavMesh.AllAreas)) from = src.position;
        float eye = tuning != null ? tuning.eyeHeight : 1.65f;
        LayerMask blockers = tuning != null ? tuning.sightBlockers : (LayerMask)~((1 << 1) | (1 << 2));
        Vector3 best = Vector3.zero;
        float bestScore = float.MaxValue;
        foreach (float r in new[] { distance, distance + 1.2f, distance + 2.5f })
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                p.y = c.y - 0.9f;
                if (!NavMesh.SamplePosition(p, out var hit, 0.8f, NavMesh.AllAreas)) continue;
                if (Physics.Linecast(hit.position + Vector3.up * eye, c, out var block, blockers, QueryTriggerInteraction.Ignore)
                    && block.collider.GetComponentInParent<PlayerController>() == null) continue;
                if (!NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, pathProbe) || pathProbe.status != NavMeshPathStatus.PathComplete) continue;
                float score = Vector3.Distance(hit.position, from) + Vector3.Distance(hit.position, c) * 2f;
                if (score < bestScore) { bestScore = score; best = hit.position; }
            }
        if (bestScore < float.MaxValue) return best;
        Vector3 q = c + Vector3.down * 0.9f;
        foreach (float r in new[] { 2f, 3.5f, 5f })
            if (NavMesh.SamplePosition(q, out var near, r, NavMesh.AllAreas) && Mathf.Abs(near.position.y - q.y) < 1f
                && NavMesh.CalculatePath(from, near.position, NavMesh.AllAreas, pathProbe) && pathProbe.status == NavMeshPathStatus.PathComplete)
                return near.position;
        return q;
    }

    // ---------------------------------------------------------------- leaving

    private void BeginLeaving()
    {
        leaveStart = Time.time;
        foreach (var h in hunters)
        {
            if (!h.isActiveAndEnabled) continue;
            h.SetCue(false);
            HunterBrain other = null;
            float best = float.MaxValue;
            foreach (var o in hunters)
                if (o != h && o.isActiveAndEnabled && Vector3.Distance(o.transform.position, h.transform.position) < best)
                { best = Vector3.Distance(o.transform.position, h.transform.position); other = o; }
            h.LookAt(other != null && best < 30f ? other.transform.position : h.transform.position + h.transform.forward, 2.2f);
            tasks[h].job = Job.Leaving;
        }
    }

    private void TickLeave(PlayerStealth player)
    {
        if (Time.time - leaveStart < 2.4f) return;
        foreach (var h in hunters)
        {
            if (!h.isActiveAndEnabled) continue;
            var t = tasks[h];
            if (t.job == Job.Leaving)
            {
                float s = RouteDistance(h.transform.position), ps = RouteDistance(player.transform.position);
                t.point = RoutePoint(s + (s >= ps ? 45f : -45f));
                t.job = Job.Go;
            }
            h.GoTo(t.point, leaveSpeed);
            if (Time.time - leaveStart > 18f || Vector3.Distance(h.transform.position, player.transform.position) > 40f) { t.job = Job.Gone; h.gameObject.SetActive(false); }
        }
    }

    // ---------------------------------------------------------------- route

    public float RouteDistance(Vector3 p)
    {
        float best = float.MaxValue, at = 0f;
        for (int i = 1; i < route.Length; i++)
        {
            Vector3 a = route[i - 1], b = route[i], ab = b - a;
            float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            float d = (a + ab * k - p).sqrMagnitude;
            if (d < best) { best = d; at = routeLength[i - 1] + ab.magnitude * k; }
        }
        return at;
    }

    public Vector3 RoutePoint(float s)
    {
        if (route.Length == 0) return Vector3.zero;
        s = Mathf.Clamp(s, 0f, routeLength[route.Length - 1]);
        for (int i = 1; i < route.Length; i++)
            if (s <= routeLength[i] || i == route.Length - 1)
            {
                float seg = routeLength[i] - routeLength[i - 1];
                return Vector3.Lerp(route[i - 1], route[i], seg > 0 ? (s - routeLength[i - 1]) / seg : 0f);
            }
        return route[route.Length - 1];
    }

    public float RouteTotal => routeLength != null && routeLength.Length > 0 ? routeLength[routeLength.Length - 1] : 0f;
}
