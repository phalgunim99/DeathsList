using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Checks that a route can be survived in the worst case: every hazard armed, each one
/// arming the moment a sprinting player could first reach its arming volume, and firing
/// on that earliest schedule.
///
/// The route is turned into a grid (distance along the path x lane across it, 64 lanes).
/// A simulated player moves forward one row per step at sprint speed, can sidestep one
/// lane per step or hold still, and never goes backwards. The search keeps every reachable
/// cell per time step as bitmasks, so it explores all such paths at once, cheaply.
/// The route passes if any cell reaches the exit.
///
/// What each hazard does is modelled from its components:
///  area denial  - a disc (kill sphere + player radius) for the lethal window;
///  floor failure - the pit, deadly from the moment it fires onwards;
///  overhead drop - the falling body's footprint once it's below head height, until it's spent;
///  lateral sweep - the moving kill box along its path, until it stops.
/// Bodies that end up in the way (a van at the end of its run, a fallen load) become
/// obstacles; a vehicle at rest is an obstacle until it moves.
/// </summary>
public static class PathSurvivalValidator
{
    public const float PlayerRadius = 0.35f;
    /// <summary>Fill Result.debug with each hazard model (timings, rows, shapes).</summary>
    public static bool Verbose;
    /// <summary>Seconds a player may cross a player-set trigger later than the earliest sprint schedule.</summary>
    public const float CouplingSlack = 1.5f;
    private const float PlayerHeight = 1.85f;
    private const float RowStep = 0.35f;     // metres per row (one sprint step)
    private const int Lanes = 64;            // one bit per lane in a ulong
    private const float LaneStep = 0.2f;     // metres per lane
    private const float Gravity = 9.81f;

    public class Result
    {
        public string pathName;
        public bool passed;
        public float throughTime;     // seconds from spawn to exit on the fastest surviving path
        public float furthest;        // metres reached if it failed
        public float length;
        public string failure;
        public int hazardsOnPath;
        public float tellCoverage;        // share of samples with 3+ tells seen or heard
        public float visibleTellCoverage; // share of samples with 3+ tells in view
        public float armedCoverage;       // share of samples with 1+ hazard armed or firing
        public float averageTellsInView;
        public float averageTellsPerceived;
        /// <summary>Stretches where fewer than 3 tells are seen or heard, as "from-to m (x, z)".</summary>
        public List<string> tellGaps = new List<string>();
        /// <summary>With Verbose on: every hazard model on the path, for debugging.</summary>
        public string debug = "";

        public override string ToString()
        {
            string tells = $"3+ tells seen or heard {tellCoverage:P0} of the way (avg {averageTellsPerceived:0.0}; seen only: {visibleTellCoverage:P0}, avg {averageTellsInView:0.0}), 1+ armed {armedCoverage:P0}";
            return passed
                ? $"{pathName}: PASS, worst case survivable in {throughTime:0.0}s ({hazardsOnPath} hazards). {tells}"
                : $"{pathName}: FAIL at {furthest:0}m of {length:0}m. {failure} {tells}";
        }
    }

    private enum Kind { Area, Pit, Drop, Sweep, Pursuit, Cascade, Push }

    private class Model
    {
        public Hazard hazard;
        public Kind kind;
        public float tArm, tFire, lethal;
        public Vector2 centre; public float radius;              // area
        public Rect rect;                                         // pit / drop footprint, sweep kill box at rest
        public float tauHead;                                     // drop: when the body reaches head height
        public Vector2 dir; public float sweepLength, acc, vmax, tauStop;
        public bool blocksBefore; public Rect bodyBefore;         // sweep body at rest, until it fires
        public bool blocksAfter; public Rect bodyAfter; public float blockFrom;
        public int rowLo, rowHi;
        public float sCentre;
        // cascade: earliest disturbance; the lethal window covers every possible delay
        public float tDisturb = float.MaxValue, delayMin, delayMax;
        // pursuit: path in XZ, kill box half extents (along / across travel)
        public Vector2[] chase; public float[] chaseCum; public float halfAlong, halfAcross, tauEnd;
        // displacement: affected area and push velocity (XZ)
        public Vector2 push;
        // Triggers that move with the player (a pursuer's arming line, a cascade's disturbance):
        // where along the path the player sets it off.
        public float sTrigger = float.MaxValue;
    }

    /// <summary>Validates one path against every hazard in the scene that can arm from it.</summary>
    public static Result Validate(RoutePath path, IList<Hazard> hazards, float sprintSpeed)
    {
        path.Rebuild();
        float length = path.Length;
        int rows = Mathf.CeilToInt(length / RowStep) + 1;
        float dt = RowStep / sprintSpeed;
        var result = new Result { pathName = path.DisplayName, length = length };

        // ---- grid ----
        var cellX = new float[rows * Lanes];
        var cellZ = new float[rows * Lanes];
        var halfWidth = new float[rows];
        var rowPoint = new Vector3[rows];
        var rowRight = new Vector2[rows];
        for (int r = 0; r < rows; r++)
        {
            float s = Mathf.Min(r * RowStep, length);
            Vector3 p = path.PointAt(s), right = path.RightAt(s);
            rowPoint[r] = p;
            rowRight[r] = new Vector2(right.x, right.z);
            halfWidth[r] = Mathf.Min(path.SectionAt(s).width / 2f, (Lanes / 2 - 1) * LaneStep);
            for (int j = 0; j < Lanes; j++)
            {
                Vector3 c = p + right * LaneOffset(j);
                cellX[r * Lanes + j] = c.x;
                cellZ[r * Lanes + j] = c.z;
            }
        }

        // ---- hazard models on this path ----
        var arming = Object.FindObjectsByType<ArmingVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var disturbers = Object.FindObjectsByType<DisturbanceVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var models = new List<Model>();
        var sweepBodies = new HashSet<Rigidbody>();
        var byHazard = new Dictionary<Hazard, Model>();
        foreach (var h in hazards)
        {
            // Not isActiveAndEnabled: the spawner validates before other scripts have been enabled.
            if (h == null || !h.enabled || !h.gameObject.activeInHierarchy) continue;
            var m = BuildModel(h, path, arming, disturbers, sprintSpeed);
            if (m != null) byHazard[h] = m;
        }
        PropagateChains(byHazard);
        foreach (var kv in byHazard)
        {
            var h = kv.Key; var m = kv.Value;
            if (float.IsInfinity(m.tFire) || m.tFire >= float.MaxValue / 2f) continue; // never triggered from this path
            if (m.kind == Kind.Sweep) sweepBodies.Add(((LateralSweepHazard)h).Body);
            if (m.kind == Kind.Pursuit)
                foreach (var rb in ((PursuitHazard)h).Mover.GetComponentsInChildren<Rigidbody>(true)) sweepBodies.Add(rb);
            // Rows this hazard can affect: any row whose centreline passes near its region.
            Rect region = Region(m);
            float reach = Mathf.Max(region.width, region.height) / 2f + 7f;
            Vector2 rc = region.center;
            m.rowLo = rows; m.rowHi = -1;
            for (int r = 0; r < rows; r++)
            {
                Vector2 rp = new Vector2(rowPoint[r].x, rowPoint[r].z);
                bool near = m.kind == Kind.Pursuit
                    ? DistanceToPolyline(rp, m.chase) <= m.halfAcross + m.halfAlong + 7f
                    : (rp - rc).sqrMagnitude <= reach * reach;
                if (near) { m.rowLo = Mathf.Min(m.rowLo, r); m.rowHi = Mathf.Max(m.rowHi, r); }
            }
            if (m.rowHi < 0) continue;
            models.Add(m);
        }
        result.hazardsOnPath = models.Count;

        // A hazard the player sets off by passing a line can't have fired while they're still
        // behind it: from its trigger time on, positions behind the line are inconsistent with
        // this scenario and are dropped. Stops the search from waiting for a pursuer to go by.
        var coupled = new List<(int row, float time)>();
        foreach (var m in models)
        {
            if (m.sTrigger >= float.MaxValue / 2f) continue;
            float t0 = m.kind == Kind.Cascade ? m.tDisturb : m.tArm;
            if (m.kind == Kind.Cascade && Mathf.Abs(t0 - m.sTrigger / sprintSpeed) > 0.01f) continue; // set off by a chain instead
            coupled.Add((Mathf.Clamp(Mathf.FloorToInt(m.sTrigger / RowStep), 0, rows - 1), t0));
        }

        if (Verbose)
        {
            var sb = new StringBuilder();
            foreach (var m in models)
            {
                sb.Append($"{m.hazard.name} [{m.kind}] arm {m.tArm:0.00} fire {m.tFire:0.00} lethal {m.lethal:0.00} rows {m.rowLo}-{m.rowHi}");
                if (m.kind == Kind.Pursuit) sb.Append($" pathLen {m.chaseCum[m.chaseCum.Length - 1]:0.0} acc {m.acc} vmax {m.vmax} tauEnd {m.tauEnd:0.00} half along/across {m.halfAlong:0.00}/{m.halfAcross:0.00}");
                if (m.kind == Kind.Push) sb.Append($" push ({m.push.x:0.0},{m.push.y:0.0}) rect {m.rect}");
                sb.Append('\n');
            }
            result.debug = sb.ToString();
        }

        // ---- static obstacles and floor ----
        var free = new ulong[rows];
        var overlaps = new Collider[16];
        for (int r = 0; r < rows; r++)
        {
            ulong bits = 0;
            for (int j = 0; j < Lanes; j++)
            {
                if (Mathf.Abs(LaneOffset(j)) > halfWidth[r] - PlayerRadius * 0.5f) continue;
                Vector3 c = new Vector3(cellX[r * Lanes + j], 0f, cellZ[r * Lanes + j]);
                if (!Physics.Raycast(c + Vector3.up * 0.6f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue; // no floor
                if (Blocked(c, overlaps, sweepBodies)) continue;
                bits |= 1UL << j;
            }
            free[r] = bits;
        }

        // ---- search ----
        var cur = new ulong[rows];
        var next = new ulong[rows];
        var transient = new ulong[rows];
        var permanent = new ulong[rows];
        var ice = new ulong[rows];
        var iceShift = new int[rows];
        var iceTouched = new List<int>();
        var permanentDone = new bool[models.Count];
        var touched = new List<int>();
        for (int j = 0; j < Lanes; j++)
            if (Mathf.Abs(LaneOffset(j)) <= 0.6f) cur[0] |= 1UL << j;
        cur[0] &= free[0];
        if (cur[0] == 0) { result.failure = "The start of the path is blocked."; return result; }

        float maxTime = length / sprintSpeed * 3f + 15f;
        int steps = Mathf.CeilToInt(maxTime / dt);
        int furthestRow = 0, deathStep = -1;
        for (int k = 0; k < steps; k++)
        {
            float t = (k + 1) * dt;

            // Hazard masks for time t: permanent ones are merged once, the rest rebuilt per step.
            foreach (int r in touched) transient[r] = 0;
            touched.Clear();
            foreach (int r in iceTouched) { ice[r] = 0; iceShift[r] = 0; }
            iceTouched.Clear();
            for (int i = 0; i < models.Count; i++)
            {
                var m = models[i];
                if (!permanentDone[i] && IsPermanentFrom(m, out float from) && t >= from)
                {
                    StampPermanent(m, rows, halfWidth, cellX, cellZ, permanent);
                    permanentDone[i] = true;
                }
                if (m.kind == Kind.Push) StampIce(m, t, dt, rows, cellX, cellZ, rowRight, ice, iceShift, iceTouched);
                else StampTransient(m, t, rows, halfWidth, cellX, cellZ, transient, touched);
            }

            int behind = -1;
            // Slack: crossing a little late just delays the real hazard, while here it keeps its
            // earliest start, so a late player still faces a harsher version. Waiting it out isn't allowed.
            foreach (var c in coupled) if (t >= c.time + CouplingSlack && c.row > behind) behind = c.row;

            bool any = false;
            for (int r = 0; r < rows; r++)
            {
                // On active ice the sideways move is forced (and stops at walls); elsewhere it's free.
                ulong c = cur[r], ci = c & ice[r], cn = c & ~ice[r];
                ulong reach = cn | (cn << 1) | (cn >> 1) | Push(ci, iceShift[r], free[r]);
                if (r > 0)
                {
                    ulong pv = cur[r - 1], pi = pv & ice[r - 1], pn = pv & ~ice[r - 1];
                    reach |= pn | Push(pi, iceShift[r - 1], free[r]);
                }
                ulong n = r < behind ? 0UL : reach & free[r] & ~permanent[r] & ~transient[r];
                next[r] = n;
                if (n != 0) { any = true; if (r > furthestRow) furthestRow = r; }
            }
            if (next[rows - 1] != 0)
            {
                result.passed = true;
                result.throughTime = t;
                break;
            }
            if (!any) { deathStep = k; break; }
            var swap = cur; cur = next; next = swap;
        }

        result.furthest = furthestRow * RowStep;
        if (!result.passed)
        {
            float s = result.furthest;
            var near = new StringBuilder();
            foreach (var m in models)
                if (Mathf.Abs(m.sCentre - s) < 10f)
                    near.Append(m.hazard.name).Append(m.kind == Kind.Push ? " (pushes from " : " (fires ").Append(m.tFire.ToString("0.0")).Append("s) ");
            Vector3 at = path.PointAt(s);
            result.failure = deathStep >= 0
                ? $"Every way forward is deadly by {((deathStep + 1) * dt):0.0}s near ({at.x:0}, {at.z:0}). Hazards there: {near}"
                : $"No way through within {maxTime:0}s; stuck near ({at.x:0}, {at.z:0}). Hazards there: {near}";
        }

        Coverage(path, models, sprintSpeed, result);
        return result;
    }

    private static float LaneOffset(int j) => (j - (Lanes - 1) / 2f) * LaneStep;

    // ---------------------------------------------------------------- models

    // Earliest distance along the path at which a sprinter first touches one of these volumes.
    private static float FirstReach(RoutePath path, IEnumerable<Collider> volumes)
    {
        float best = float.MaxValue;
        foreach (var col in volumes)
            foreach (var corner in Corners(col.bounds))
            {
                float s = path.Project(corner, out float lat);
                if (Mathf.Abs(lat) <= path.SectionAt(s).width / 2f + 1f) best = Mathf.Min(best, s);
            }
        return best;
    }

    private static Model BuildModel(Hazard h, RoutePath path, ArmingVolume[] arming, DisturbanceVolume[] disturbers, float sprint)
    {
        var armCols = new List<Collider>();
        foreach (var a in arming) if (a.Target == h) armCols.Add(a.GetComponent<Collider>());
        float sArm = FirstReach(path, armCols);

        var m = new Model { hazard = h, lethal = h.LethalSeconds };
        m.tArm = sArm < float.MaxValue ? sArm / sprint : float.MaxValue;
        m.tFire = m.tArm < float.MaxValue ? m.tArm + h.ArmSeconds : float.MaxValue;

        // ---- kinds without kill volumes of their own ----
        if (h is DisplacementHazard disp)
        {
            if (disp.Area == null) return null;
            m.kind = Kind.Push;
            m.rect = XZ(disp.Area.bounds, 0f); // pushed while your centre is on it
            Vector3 pw = disp.PushWorld;
            m.push = new Vector2(pw.x, pw.z);
            m.sCentre = path.Project(disp.Area.bounds.center, out _);
            return m;
        }

        var kills = h.GetComponentsInChildren<KillVolume>(true);
        if (kills.Length == 0) return null;
        Bounds kb = kills[0].GetComponent<Collider>().bounds;
        for (int i = 1; i < kills.Length; i++) kb.Encapsulate(kills[i].GetComponent<Collider>().bounds);

        switch (h)
        {
            case AreaDenialHazard area:
            {
                m.kind = Kind.Area;
                var sphere = kills[0].GetComponent<SphereCollider>();
                Vector3 c = sphere != null ? sphere.bounds.center : kb.center;
                m.centre = new Vector2(c.x, c.z);
                m.radius = (sphere != null ? sphere.bounds.extents.x : area.LethalRadius) + PlayerRadius;
                break;
            }
            case FloorFailureHazard _:
                m.kind = Kind.Pit;
                m.rect = XZ(kb, 0.05f); // your centre over the hole and you fall
                break;
            case OverheadDropHazard drop:
            {
                m.kind = Kind.Drop;
                m.rect = XZ(kb, PlayerRadius);
                float drop0 = kb.min.y - PlayerHeight;
                float v0 = drop.DropImpulse;
                m.tauHead = drop0 <= 0f ? 0f : (-v0 + Mathf.Sqrt(v0 * v0 + 2f * Gravity * drop0)) / Gravity;
                Bounds body = BodyBounds(drop.Body);
                if (body.size.y > 0.3f)
                {
                    // Lands roughly where it was hanging and stays as an obstacle.
                    m.blocksAfter = true;
                    m.bodyAfter = XZ(body, PlayerRadius);
                    m.blockFrom = m.tFire + m.lethal;
                }
                break;
            }
            case CascadeHazard cascade:
            {
                m.kind = Kind.Cascade;
                var sphere = kills[0].GetComponent<SphereCollider>();
                Vector3 c = sphere != null ? sphere.bounds.center : kb.center;
                m.centre = new Vector2(c.x, c.z);
                m.radius = (sphere != null ? sphere.bounds.extents.x : Mathf.Max(kb.extents.x, kb.extents.z)) + PlayerRadius;
                m.delayMin = cascade.DelayRange.x;
                m.delayMax = cascade.DelayRange.y;
                var dcols = new List<Collider>();
                foreach (var d in disturbers) if (d.Target == cascade) dcols.Add(d.GetComponent<Collider>());
                float sD = FirstReach(path, dcols);
                if (sD < float.MaxValue) { m.tDisturb = sD / sprint; m.sTrigger = sD; }
                SetCascadeWindow(m, h);
                // Spilled contents stay where they land; treat the middle of the spill as blocked.
                m.blocksAfter = true;
                float br = Mathf.Max(0.8f, m.radius - PlayerRadius - 1f);
                m.bodyAfter = new Rect(m.centre.x - br, m.centre.y - br, br * 2f, br * 2f);
                break;
            }
            case PursuitHazard pursuit:
            {
                m.kind = Kind.Pursuit;
                m.sTrigger = sArm;
                var pts = pursuit.PathWorld;
                m.chase = new Vector2[pts.Length];
                m.chaseCum = new float[pts.Length];
                for (int i = 0; i < pts.Length; i++)
                {
                    m.chase[i] = new Vector2(pts[i].x, pts[i].z);
                    if (i > 0) m.chaseCum[i] = m.chaseCum[i - 1] + (m.chase[i] - m.chase[i - 1]).magnitude;
                }
                m.acc = Mathf.Max(0.1f, pursuit.Acceleration);
                m.vmax = Mathf.Max(0.1f, pursuit.MaxSpeed);
                m.tauEnd = TimeToTravel(m, m.chaseCum[m.chaseCum.Length - 1]);
                m.lethal = Mathf.Min(h.LethalSeconds, m.tauEnd);
                var box = kills[0].GetComponent<BoxCollider>();
                Vector3 size = box != null ? Vector3.Scale(box.size, box.transform.lossyScale) : kb.size;
                m.halfAcross = Mathf.Abs(size.x) / 2f + PlayerRadius;
                m.halfAlong = Mathf.Abs(size.z) / 2f + PlayerRadius;
                m.rect = XZ(kb, PlayerRadius);
                // Parked, it's a solid obstacle until it starts rolling.
                var moverBody = pursuit.Mover.GetComponent<Rigidbody>();
                if (moverBody != null)
                {
                    Bounds body = BodyBounds(moverBody);
                    if (body.min.y < PlayerHeight && body.max.y > 0.3f) { m.blocksBefore = true; m.bodyBefore = XZ(body, PlayerRadius); }
                }
                break;
            }
            case LateralSweepHazard sweep:
            {
                m.kind = Kind.Sweep;
                Vector3 a = sweep.PathStartWorld, b = sweep.PathEndWorld;
                Vector2 d = new Vector2(b.x - a.x, b.z - a.z);
                m.sweepLength = d.magnitude;
                m.dir = m.sweepLength > 0.001f ? d / m.sweepLength : Vector2.zero;
                m.acc = Mathf.Max(0.1f, sweep.Acceleration);
                m.vmax = Mathf.Max(0.1f, sweep.MaxSpeed);
                m.tauStop = TimeToTravel(m, m.sweepLength);
                m.rect = XZ(kb, PlayerRadius);
                Bounds body = BodyBounds(sweep.Body);
                bool inBodyHeight = body.min.y < PlayerHeight && body.max.y > 0.3f;
                if (inBodyHeight)
                {
                    m.blocksBefore = true;
                    m.bodyBefore = XZ(body, PlayerRadius);
                    m.blocksAfter = true;
                    m.bodyAfter = Shift(XZ(body, PlayerRadius), m.dir * m.sweepLength);
                    m.blockFrom = m.tFire + Mathf.Min(m.tauStop, m.lethal);
                }
                break;
            }
            default:
                return null;
        }
        m.sCentre = path.Project(kb.center, out _);
        return m;
    }

    private static float Travel(Model m, float tau)
    {
        float t1 = m.vmax / m.acc;
        float d = tau < t1 ? 0.5f * m.acc * tau * tau : 0.5f * m.acc * t1 * t1 + m.vmax * (tau - t1);
        float limit = m.kind == Kind.Pursuit ? m.chaseCum[m.chaseCum.Length - 1] : m.sweepLength;
        return Mathf.Min(d, limit);
    }

    private static void SetCascadeWindow(Model m, Hazard h)
    {
        if (m.tDisturb >= float.MaxValue / 2f) { m.tFire = float.MaxValue; return; }
        // The delay is random, so the stack is treated as deadly across every possible firing time.
        m.tFire = m.tDisturb + m.delayMin;
        m.tArm = m.tFire - h.ArmSeconds;
        m.lethal = (m.delayMax - m.delayMin) + h.LethalSeconds;
    }

    /// <summary>
    /// A firing cascade sets off its links: a linked cascade is disturbed, anything else is
    /// armed. Uses the earliest the parent could fire. Repeats so chains of chains resolve.
    /// </summary>
    private static void PropagateChains(Dictionary<Hazard, Model> models)
    {
        for (int pass = 0; pass < 8; pass++)
        {
            bool changed = false;
            foreach (var kv in models)
            {
                if (!(kv.Key is CascadeHazard parent) || kv.Value.tFire >= float.MaxValue / 2f) continue;
                float fire = kv.Value.tFire;
                foreach (var link in parent.Links)
                {
                    if (link == null || !models.TryGetValue(link, out var child)) continue;
                    if (child.kind == Kind.Cascade)
                    {
                        if (fire < child.tDisturb) { child.tDisturb = fire; SetCascadeWindow(child, link); changed = true; }
                    }
                    else if (fire < child.tArm)
                    {
                        child.tArm = fire;
                        child.tFire = fire + link.ArmSeconds;
                        changed = true;
                    }
                }
            }
            if (!changed) break;
        }
    }

    private static Vector2 ChasePoint(Model m, float along, out Vector2 dir)
    {
        int i = 1;
        while (i < m.chase.Length - 1 && along > m.chaseCum[i]) i++;
        float seg = m.chaseCum[i] - m.chaseCum[i - 1];
        float t = seg > 0f ? Mathf.Clamp01((along - m.chaseCum[i - 1]) / seg) : 1f;
        dir = (m.chase[i] - m.chase[i - 1]).normalized;
        return Vector2.Lerp(m.chase[i - 1], m.chase[i], t);
    }

    private static float DistanceToPolyline(Vector2 p, Vector2[] line)
    {
        float best = float.MaxValue;
        for (int i = 1; i < line.Length; i++)
        {
            Vector2 a = line[i - 1], ab = line[i] - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
        }
        return best;
    }

    // Moves bits sideways k lanes, one lane at a time; a bit that would go into a wall stays put.
    private static ulong Push(ulong bits, int k, ulong free)
    {
        if (bits == 0 || k == 0) return bits;
        for (int i = 0; i < Mathf.Abs(k); i++)
        {
            if (k > 0) { ulong mover = bits & (free >> 1); bits = (mover << 1) | (bits & ~(free >> 1)); }
            else { ulong mover = bits & (free << 1); bits = (mover >> 1) | (bits & ~(free << 1)); }
        }
        return bits;
    }

    private static void StampIce(Model m, float t, float dt, int rows, float[] cx, float[] cz, Vector2[] rowRight,
                                 ulong[] ice, int[] shift, List<int> touched)
    {
        if (t < m.tFire || t > m.tFire + m.lethal) return;
        for (int r = Mathf.Max(0, m.rowLo); r <= Mathf.Min(rows - 1, m.rowHi); r++)
        {
            ulong bits = 0;
            for (int j = 0; j < Lanes; j++)
                if (m.rect.Contains(new Vector2(cx[r * Lanes + j], cz[r * Lanes + j]))) bits |= 1UL << j;
            if (bits == 0) continue;
            if (ice[r] == 0) touched.Add(r);
            ice[r] |= bits;
            float lanesPerStep = Vector2.Dot(m.push, rowRight[r]) * dt / LaneStep;
            int k = Mathf.RoundToInt(lanesPerStep);
            if (k == 0 && Mathf.Abs(lanesPerStep) > 0.25f) k = lanesPerStep > 0f ? 1 : -1;
            shift[r] = k;
        }
    }

    private static float TimeToTravel(Model m, float distance)
    {
        float t1 = m.vmax / m.acc, d1 = 0.5f * m.acc * t1 * t1;
        return distance <= d1 ? Mathf.Sqrt(2f * distance / m.acc) : t1 + (distance - d1) / m.vmax;
    }

    private static Rect Region(Model m)
    {
        switch (m.kind)
        {
            case Kind.Area:
            case Kind.Cascade: return new Rect(m.centre.x - m.radius, m.centre.y - m.radius, m.radius * 2f, m.radius * 2f);
            case Kind.Push: return m.rect;
            case Kind.Pursuit:
            {
                Rect r = new Rect(m.chase[0], Vector2.zero);
                foreach (var p in m.chase) r = Union(r, new Rect(p, Vector2.zero));
                return r;
            }
            case Kind.Sweep:
            {
                Rect end = Shift(m.rect, m.dir * m.sweepLength);
                return Union(m.blocksBefore ? Union(m.rect, m.bodyBefore) : m.rect, end);
            }
            default: return m.blocksAfter ? Union(m.rect, m.bodyAfter) : m.rect;
        }
    }

    private static bool IsPermanentFrom(Model m, out float from)
    {
        if (m.kind == Kind.Pit) { from = m.tFire; return true; }
        if (m.blocksAfter) { from = m.blockFrom; return true; }
        from = 0f;
        return false;
    }

    private static void StampPermanent(Model m, int rows, float[] halfWidth, float[] cx, float[] cz, ulong[] mask)
    {
        Rect shape = m.kind == Kind.Pit ? m.rect : m.bodyAfter;
        for (int r = Mathf.Max(0, m.rowLo); r <= Mathf.Min(rows - 1, m.rowHi); r++)
            for (int j = 0; j < Lanes; j++)
                if (shape.Contains(new Vector2(cx[r * Lanes + j], cz[r * Lanes + j]))) mask[r] |= 1UL << j;
    }

    private static void StampTransient(Model m, float t, int rows, float[] halfWidth, float[] cx, float[] cz, ulong[] mask, List<int> touched)
    {
        float tau = t - m.tFire;
        bool lethal = false, blocking = false;
        Rect shape = default;
        switch (m.kind)
        {
            case Kind.Area:
            case Kind.Cascade:
                lethal = tau >= 0f && tau <= m.lethal;
                break;
            case Kind.Pursuit:
                if (tau < 0f && m.blocksBefore) { blocking = true; shape = m.bodyBefore; }
                else lethal = tau >= 0f && tau <= m.lethal;
                break;
            case Kind.Drop:
                lethal = tau >= m.tauHead && tau <= m.lethal;
                shape = m.rect;
                break;
            case Kind.Sweep:
                if (tau < 0f && m.blocksBefore) { blocking = true; shape = m.bodyBefore; }
                else if (tau >= 0f && tau <= Mathf.Min(m.lethal, m.tauStop)) { lethal = true; shape = Shift(m.rect, m.dir * Travel(m, tau)); }
                break;
        }
        if (!lethal && !blocking) return;

        Vector2 chasePos = default, chaseDir = default;
        if (m.kind == Kind.Pursuit) chasePos = ChasePoint(m, Travel(m, tau), out chaseDir);

        for (int r = Mathf.Max(0, m.rowLo); r <= Mathf.Min(rows - 1, m.rowHi); r++)
        {
            ulong bits = 0;
            for (int j = 0; j < Lanes; j++)
            {
                var p = new Vector2(cx[r * Lanes + j], cz[r * Lanes + j]);
                bool hit;
                if (m.kind == Kind.Area || m.kind == Kind.Cascade) hit = (p - m.centre).sqrMagnitude < m.radius * m.radius;
                else if (m.kind == Kind.Pursuit && !blocking)
                {
                    Vector2 rel = p - chasePos;
                    hit = Mathf.Abs(Vector2.Dot(rel, chaseDir)) <= m.halfAlong
                       && Mathf.Abs(rel.x * chaseDir.y - rel.y * chaseDir.x) <= m.halfAcross;
                }
                else hit = shape.Contains(p);
                if (hit) bits |= 1UL << j;
            }
            if (bits != 0)
            {
                if (mask[r] == 0) touched.Add(r);
                mask[r] |= bits;
            }
        }
    }

    // ---------------------------------------------------------------- helpers

    private static bool Blocked(Vector3 c, Collider[] buffer, HashSet<Rigidbody> ignoreBodies)
    {
        int n = Physics.OverlapCapsuleNonAlloc(c + Vector3.up * (PlayerRadius + 0.3f), c + Vector3.up * (PlayerHeight - PlayerRadius),
            PlayerRadius * 0.9f, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var col = buffer[i];
            if (col.GetComponentInParent<PlayerController>() != null || col.GetComponentInParent<Npc>() != null) continue;
            if (col.attachedRigidbody != null && ignoreBodies.Contains(col.attachedRigidbody)) continue;
            return true;
        }
        return false;
    }

    private static Bounds BodyBounds(Rigidbody body)
    {
        var cols = body.GetComponentsInChildren<Collider>(true);
        Bounds b = new Bounds(body.position, Vector3.zero);
        bool first = true;
        foreach (var c in cols)
        {
            if (c.isTrigger) continue;
            if (first) { b = c.bounds; first = false; } else b.Encapsulate(c.bounds);
        }
        return b;
    }

    private static IEnumerable<Vector3> Corners(Bounds b)
    {
        yield return new Vector3(b.min.x, 0, b.min.z);
        yield return new Vector3(b.min.x, 0, b.max.z);
        yield return new Vector3(b.max.x, 0, b.min.z);
        yield return new Vector3(b.max.x, 0, b.max.z);
        yield return new Vector3(b.center.x, 0, b.center.z);
    }

    private static Rect XZ(Bounds b, float inflate) =>
        Rect.MinMaxRect(b.min.x - inflate, b.min.z - inflate, b.max.x + inflate, b.max.z + inflate);

    private static Rect Shift(Rect r, Vector2 by) => new Rect(r.x + by.x, r.y + by.y, r.width, r.height);

    private static Rect Union(Rect a, Rect b) =>
        Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

    // ---------------------------------------------------------------- tells / armed coverage

    /// <summary>
    /// Walks the route at sprint pace along the centreline and samples, every metre, how
    /// many hazard tells the player can perceive: in view ahead (within 35 m, 60 degrees,
    /// clear line of sight) or audible (a looping tell sound, within 60% of its range).
    /// Also counts hazards armed or firing on the worst-case schedule.
    /// </summary>
    private static void Coverage(RoutePath path, List<Model> models, float sprint, Result result)
    {
        float start = path.SpawnStart, end = path.Length - 2f;
        int samples = 0, perceivedOk = 0, visibleOk = 0, armedOk = 0, seenTotal = 0, perceivedTotal = 0;
        float gapStart = -1f;
        var tells = new List<(Vector3 p, Hazard h, Vector3 sound, float hearing)>();
        foreach (var m in models)
        {
            if (m.hazard.Tell == null) continue;
            Vector3 p = m.hazard.Tell.transform.position;
            bool first = true; Bounds b = default;
            foreach (var rr in m.hazard.Tell.GetComponentsInChildren<Renderer>(true))
            {
                if (rr is ParticleSystemRenderer) continue;
                if (first) { b = rr.bounds; first = false; } else b.Encapsulate(rr.bounds);
            }
            if (!first) p = b.center;
            Vector3 sound = p; float hearing = 0f;
            foreach (var a in m.hazard.GetComponentsInChildren<AudioSource>(true))
                if (a.loop && a.playOnAwake && a.clip != null) { sound = a.transform.position; hearing = Mathf.Max(hearing, a.maxDistance * 0.6f); }
            tells.Add((p, m.hazard, sound, hearing));
        }

        for (float s = start; s < end; s += 1f)
        {
            samples++;
            float t = s / sprint;
            Vector3 eye = path.PointAt(s) + Vector3.up * 1.6f;
            Vector3 fwd = path.TangentAt(s);
            int seen = 0, perceived = 0;
            foreach (var (p, h, sound, hearing) in tells)
            {
                bool visible = false;
                Vector3 to = p - eye;
                if (to.magnitude <= 35f && to.magnitude >= 0.5f && Vector3.Angle(fwd, new Vector3(to.x, 0f, to.z)) <= 60f)
                {
                    // Aim just above the tell (many sit on the floor) and accept a hit right beside it.
                    Vector3 target = p + Vector3.up * 0.2f;
                    visible = !Physics.Linecast(eye, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                              || hit.collider.GetComponentInParent<Hazard>() == h
                              || (hit.point - target).magnitude < 0.6f;
                }
                bool audible = hearing > 0f && (sound - eye).magnitude <= hearing;
                if (visible) seen++;
                if (visible || audible) perceived++;
            }
            int armed = 0;
            foreach (var m in models)
                if (t >= m.tArm && t <= m.tFire + m.lethal) armed++;
            seenTotal += seen; perceivedTotal += perceived;
            if (seen >= 3) visibleOk++;
            if (perceived >= 3) perceivedOk++;
            if (armed >= 1) armedOk++;

            if (perceived < 3) { if (gapStart < 0f) gapStart = s; }
            else if (gapStart >= 0f) { AddGap(path, result, gapStart, s); gapStart = -1f; }
        }
        if (gapStart >= 0f) AddGap(path, result, gapStart, end);
        if (samples > 0)
        {
            result.tellCoverage = perceivedOk / (float)samples;
            result.visibleTellCoverage = visibleOk / (float)samples;
            result.armedCoverage = armedOk / (float)samples;
            result.averageTellsInView = seenTotal / (float)samples;
            result.averageTellsPerceived = perceivedTotal / (float)samples;
        }
    }

    public static void LogFailure(string context, Result r)
    {
        Debug.LogError($"[Block validation] ===== SURVIVABILITY BROKEN ===== {context}: {r}\n" +
                       "Every hazard armed on its earliest schedule leaves no way through this route at sprint speed. " +
                       "Lower the density for this route, or move/replace the hazards listed.");
    }

    private static void AddGap(RoutePath path, Result result, float a, float b)
    {
        if (b - a < 2f) return;
        Vector3 pa = path.PointAt(a), pb = path.PointAt(b);
        result.tellGaps.Add($"{a:0}-{b:0}m ({pa.x:0},{pa.z:0})->({pb.x:0},{pb.z:0})");
    }

    /// <summary>Validates every path and reports. Loud console errors for any failure.</summary>
    public static List<Result> ValidateAll(IList<RoutePath> paths, float sprintSpeed, string context, bool failuresAreErrors = true)
    {
        Physics.SyncTransforms();
        var hazards = Object.FindObjectsByType<Hazard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var results = new List<Result>();
        foreach (var p in paths)
        {
            if (p == null || !p.IsFullRoute) continue;
            var r = Validate(p, hazards, sprintSpeed);
            results.Add(r);
            if (r.passed) Debug.Log($"[Block validation] {context}: {r}");
            else if (failuresAreErrors) LogFailure(context, r);
            else Debug.Log($"[Block validation] {context}: layout rejected, re-rolling. {r}");
        }
        return results;
    }
}
