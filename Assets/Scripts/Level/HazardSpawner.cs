using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fills each route with hazards between the hand-placed ones, at the density set on
/// GameRunner. Hazards come from a weighted pool of templates made from hand-built hazards,
/// so every tell and arming cue is intact. Placement varies variant, side of street,
/// spacing, height (where a template allows it) and arming lead.
///
/// Every layout is checked with PathSurvivalValidator. A layout that leaves any route
/// impassable in the worst case is thrown away and re-rolled; if no attempt passes, the
/// spawner keeps the last one and logs loud errors so the density can be fixed.
///
/// Runs before every other script's Awake, so the runner, director, replay recorder and
/// route groups all see the spawned hazards as if they had been placed by hand.
/// </summary>
[DefaultExecutionOrder(-500)]
public class HazardSpawner : MonoBehaviour
{
    [SerializeField] private GameRunner runner;
    [SerializeField] private HazardPool pool;
    [SerializeField] private RoutePath[] paths;

    [Header("Run")]
    [SerializeField] private bool spawnOnAwake = true;
    [Tooltip("0 = a new random layout every run.")]
    [SerializeField] private int seed;
    [SerializeField] private int maxAttempts = 12;
    [Tooltip("Sprint speed used for the worst-case schedule; should match the player.")]
    [SerializeField] private float sprintSpeed = 6.5f;

    [Header("Placement")]
    [Tooltip("Arming distance as a multiple of (sprint speed x arm time). Below 1 a sprinter beats it; above 1 they arrive as it fires.")]
    [SerializeField] private Vector2 leadRange = new Vector2(0.6f, 1.3f);
    [Tooltip("Keep templates this far (beyond half the street width) from corners.")]
    [SerializeField] private float cornerClearance = 2f;
    [Tooltip("Keep clear of NPC wander points and death marks by this much along the route.")]
    [SerializeField] private float npcClearance = 1.5f;
    [Tooltip("Gap kept between hazards on the same layer.")]
    [SerializeField] private float margin = 0.5f;
    [Tooltip("How much the spacing between hazards varies, +/- as a fraction.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float spacingJitter = 0.2f;

    public List<Hazard> Spawned { get; } = new List<Hazard>();
    public List<PathSurvivalValidator.Result> LastResults { get; private set; } = new List<PathSurvivalValidator.Result>();
    public int LastSeed { get; private set; }

    private GameObject container;
    private readonly Dictionary<RouteGroup, List<Hazard>> spawnedByRoute = new Dictionary<RouteGroup, List<Hazard>>();

    private void Awake()
    {
        if (!Application.isPlaying || !spawnOnAwake) return;
        if (runner == null) runner = FindFirstObjectByType<GameRunner>();
        SpawnAndValidate(preview: false);
    }

    /// <summary>Spawns a validated layout. In the editor (preview) the objects aren't saved with the scene.</summary>
    public bool SpawnAndValidate(bool preview)
    {
        var density = runner != null ? runner.Density : null;
        int baseSeed = seed != 0 ? seed : Random.Range(1, int.MaxValue);

        if (density == null || !density.enabled || pool == null)
        {
            Clear();
            LastResults = PathSurvivalValidator.ValidateAll(paths, sprintSpeed, "Hand-placed hazards only");
            return AllPassed(LastResults);
        }

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int s = baseSeed + attempt * 7919;
            Clear();
            Spawn(density, s, preview);
            LastSeed = s;
            LastResults = PathSurvivalValidator.ValidateAll(paths, sprintSpeed,
                $"Density x{density.multiplier:0.##}, seed {s}, attempt {attempt + 1}/{maxAttempts}", failuresAreErrors: false);
            if (AllPassed(LastResults))
            {
                Debug.Log($"[Hazard spawner] Placed {Spawned.Count} hazards ({Summary()}) with seed {s}; " +
                          $"worst case survivable on every route (attempt {attempt + 1}).");
                return true;
            }
        }

        foreach (var r in LastResults)
            if (!r.passed) PathSurvivalValidator.LogFailure($"Density x{density.multiplier:0.##}, seed {LastSeed} (last of {maxAttempts} attempts)", r);
        Debug.LogError($"[Hazard spawner] ===== NO SURVIVABLE LAYOUT in {maxAttempts} attempts at density x{density.multiplier:0.##} =====\n" +
                       "Keeping the last layout so the problem is visible. Lower the multiplier or the per-route density " +
                       "for the routes reported above.");
        return false;
    }

    private static bool AllPassed(List<PathSurvivalValidator.Result> results)
    {
        foreach (var r in results) if (!r.passed) return false;
        return true;
    }

    private string Summary()
    {
        var parts = new List<string>();
        foreach (var kv in spawnedByRoute) parts.Add($"{kv.Key.DisplayName} +{kv.Value.Count}");
        return string.Join(", ", parts);
    }

    /// <summary>Removes every spawned hazard and takes them back out of their routes.</summary>
    public void Clear()
    {
        foreach (var kv in spawnedByRoute)
            if (kv.Key != null) kv.Key.RemoveHazards(kv.Value);
        spawnedByRoute.Clear();
        Spawned.Clear();
        if (container != null)
        {
            container.SetActive(false); // out of physics immediately, before the next attempt
            if (Application.isPlaying) Destroy(container); else DestroyImmediate(container);
            container = null;
        }

        // Leftovers this instance no longer tracks (e.g. an editor preview from before a recompile).
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (go == null || go.name != "Procedural Hazards" || !go.scene.IsValid() || go.transform.parent != null) continue;
            go.SetActive(false);
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }
        var stale = new HashSet<Hazard>();
        foreach (var rg in FindObjectsByType<RouteGroup>(FindObjectsSortMode.None))
        {
            stale.Clear();
            foreach (var h in rg.Hazards)
                if (h != null && h.name.StartsWith("Hazard_P_")) stale.Add(h);
            rg.RemoveHazards(stale); // also drops destroyed (null) entries
        }
    }

    // ---------------------------------------------------------------- placement

    private struct Occupied { public float a, b; public HazardPool.Layer layer; }

    private void Spawn(HazardDensity density, int layoutSeed, bool preview)
    {
        var rng = new System.Random(layoutSeed);
        container = new GameObject("Procedural Hazards");
        container.SetActive(false); // nothing wakes up until the whole layout is placed
        if (preview) container.hideFlags = HideFlags.DontSave;

        var npcs = FindObjectsByType<Npc>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var path in paths)
        {
            if (path == null || path.Route == null) continue;
            path.Rebuild();
            var route = path.Route;
            float spacing = density.SpacingFor(route);
            var placed = new List<Hazard>();
            var occupied = new List<Occupied>();
            var centres = new List<float>();

            // Hand-placed hazards are fixed anchors.
            foreach (var h in route.Hazards)
            {
                if (h == null) continue;
                if (!ProjectedSpan(path, h.gameObject, out float a, out float b)) continue;
                occupied.Add(new Occupied { a = a, b = b, layer = LayerOf(h.Archetype) });
                centres.Add((a + b) / 2f);
            }
            // NPC wander areas and death marks stay clear.
            foreach (var npc in npcs)
            {
                var pts = new List<Vector3>();
                if (npc.IdlePoints != null) pts.AddRange(npc.IdlePoints);
                if (npc.FateHazard != null) pts.Add(npc.DeathMark);
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in pts)
                {
                    float s = path.Project(p, out float lat);
                    if (Mathf.Abs(lat) > path.SectionAt(s).width / 2f + 0.5f) continue;
                    lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s);
                }
                if (hi >= lo)
                {
                    occupied.Add(new Occupied { a = lo - npcClearance, b = hi + npcClearance, layer = HazardPool.Layer.Sweep });
                }
            }

            float mouth = path.SpawnStart;
            foreach (var interval in path.SpawnIntervals(cornerClearance))
            {
                float c = interval.x;
                while (c < interval.y)
                {
                    // Density: skip spots already covered by a nearby hazard.
                    if (NearestCentre(centres, c) < spacing * 0.5f) { c += 0.5f; continue; }

                    var section = path.SectionAt(c);
                    bool done = false;
                    float placedAt = c;
                    // Every variant that fits here, in weighted-random order; each tried at the
                    // spot and nudged up to 1.5 m either way before giving up on it.
                    foreach (var entry in WeightedOrder(rng, section.width, section.ceiling))
                    {
                        float half = entry.footprintLength / 2f;
                        foreach (float nudge in Nudges)
                        {
                            float at = c + nudge;
                            float lo = at - half - margin, hi = at + half + margin;
                            if (lo < interval.x || hi > interval.y) continue;
                            if (NearestCentre(centres, at) < spacing * 0.4f) continue;
                            if (!LayerFree(occupied, entry.layer, lo, hi)) continue;

                            var hazard = Place(entry, path, at, path.SectionAt(at), mouth, rng, route.DisplayName, placed.Count);
                            if (hazard == null) continue;
                            placed.Add(hazard);
                            occupied.Add(new Occupied { a = at - half, b = at + half, layer = entry.layer });
                            centres.Add(at);
                            placedAt = at;
                            done = true;
                            break;
                        }
                        if (done) break;
                    }
                    c = done ? placedAt + spacing * (1f + Range(rng, -spacingJitter, spacingJitter)) : c + 0.5f;
                }
            }

            if (placed.Count > 0)
            {
                route.AddHazards(placed);
                spawnedByRoute[route] = placed;
                Spawned.AddRange(placed);
            }
        }

        container.SetActive(true); // wake everything up at once
    }

    private Hazard Place(HazardPool.Entry entry, RoutePath path, float s, RoutePath.Section section, float mouth,
                         System.Random rng, string routeName, int index)
    {
        bool mirror = entry.mirrorable && rng.NextDouble() < 0.5;
        Vector3 fwd = path.TangentAt(s);
        Quaternion rot = Quaternion.LookRotation(mirror ? -fwd : fwd, Vector3.up);
        var go = Instantiate(entry.prefab, path.PointAt(s), rot, container.transform);
        go.name = $"Hazard_P_{routeName.Replace(" ", "")}_{index:00}_{entry.label}";

        // Wall-mounted templates slide across to sit against the wall of a wider (or narrower) street.
        if (entry.wallAttached && Mathf.Abs(section.width - entry.templateWidth) > 0.05f)
        {
            float shift = (section.width - entry.templateWidth) / 2f * entry.wallSide;
            go.transform.position += rot * Vector3.right * shift;
        }

        var hazard = go.GetComponentInChildren<Hazard>(true);
        if (hazard == null) { DestroyImmediate(go); return null; }

        // Height: raise or lower the elevated parts (the falling body and anything hung up high).
        if (entry.heightJitter > 0f && hazard is OverheadDropHazard drop && drop.Body != null)
        {
            float top = TopOf(go);
            float killBottom = float.MaxValue;
            foreach (var k in go.GetComponentsInChildren<KillVolume>(true)) killBottom = Mathf.Min(killBottom, k.GetComponent<Collider>().bounds.min.y);
            float raise = Mathf.Min(entry.heightJitter, section.ceiling - 0.2f - top);
            float lower = Mathf.Max(0f, Mathf.Min(0.5f, killBottom - 2.2f));
            float dy = Range(rng, -lower, Mathf.Max(0f, raise));
            if (Mathf.Abs(dy) > 0.01f)
                foreach (Transform child in hazard.transform)
                    if (child == drop.Body.transform || MinY(child) > 2f) child.position += Vector3.up * dy;
        }

        // Arming volume at a varied lead, never before the route's mouth.
        if (!entry.hasOwnArming)
        {
            float lead = Range(rng, leadRange.x, leadRange.y) * sprintSpeed * hazard.ArmSeconds;
            float sArm = Mathf.Max(mouth + 0.3f, s - lead);
            var armGo = new GameObject("ArmingVolume");
            armGo.transform.SetParent(go.transform, false);
            armGo.transform.SetPositionAndRotation(path.PointAt(sArm) + Vector3.up * 1.5f, Quaternion.LookRotation(path.TangentAt(sArm)));
            var box = armGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(path.SectionAt(sArm).width, 3f, 0.5f);
            armGo.AddComponent<ArmingVolume>().SetTarget(hazard);
        }
        return hazard;
    }

    private static readonly float[] Nudges = { 0f, 0.75f, -0.75f, 1.5f, -1.5f };

    /// <summary>All variants that fit, ordered by repeated weighted picks (so likelier ones tend to come first).</summary>
    private List<HazardPool.Entry> WeightedOrder(System.Random rng, float width, float ceiling)
    {
        var order = new List<HazardPool.Entry>();
        var remaining = new List<HazardPool.Entry>();
        foreach (var e in pool.entries) if (e.FitsRoute(width, ceiling)) remaining.Add(e);
        while (remaining.Count > 0)
        {
            var pick = PickEntry(rng, width, ceiling, remaining);
            order.Add(pick);
            remaining.Remove(pick);
        }
        return order;
    }

    private HazardPool.Entry PickEntry(System.Random rng, float width, float ceiling, List<HazardPool.Entry> from = null)
    {
        IEnumerable<HazardPool.Entry> source = from ?? (IEnumerable<HazardPool.Entry>)pool.entries;
        // Each archetype gets an equal share, split between its variants that fit here.
        var fits = new List<HazardPool.Entry>();
        var perArchetype = new Dictionary<HazardArchetype, int>();
        foreach (var e in source)
        {
            if (!e.FitsRoute(width, ceiling)) continue;
            var h = e.prefab.GetComponentInChildren<Hazard>(true);
            if (h == null) continue;
            fits.Add(e);
            perArchetype[h.Archetype] = perArchetype.TryGetValue(h.Archetype, out int n) ? n + 1 : 1;
        }
        if (fits.Count == 0) return null;
        float total = 0f;
        var weights = new float[fits.Count];
        for (int i = 0; i < fits.Count; i++)
        {
            var arche = fits[i].prefab.GetComponentInChildren<Hazard>(true).Archetype;
            weights[i] = fits[i].weight / perArchetype[arche];
            total += weights[i];
        }
        float pick = (float)rng.NextDouble() * total;
        for (int i = 0; i < fits.Count; i++)
        {
            pick -= weights[i];
            if (pick <= 0f) return fits[i];
        }
        return fits[fits.Count - 1];
    }

    // ---------------------------------------------------------------- helpers

    public static HazardPool.Layer LayerOf(HazardArchetype a) =>
        a == HazardArchetype.OverheadDrop ? HazardPool.Layer.Overhead
        : a == HazardArchetype.LateralSweep ? HazardPool.Layer.Sweep
        : HazardPool.Layer.Floor;

    // Floor and overhead hazards can share a stretch; a sweep needs it to itself.
    private static bool LayerFree(List<Occupied> occupied, HazardPool.Layer layer, float a, float b)
    {
        foreach (var o in occupied)
        {
            if (o.b <= a || o.a >= b) continue;
            if (layer == HazardPool.Layer.Sweep || o.layer == HazardPool.Layer.Sweep || o.layer == layer) return false;
        }
        return true;
    }

    private static float NearestCentre(List<float> centres, float s)
    {
        float best = float.MaxValue;
        foreach (var c in centres) best = Mathf.Min(best, Mathf.Abs(c - s));
        return best;
    }

    /// <summary>The stretch of path a hazard's visible parts cover (ignoring parts far off the street, like a crane tower).</summary>
    public static bool ProjectedSpan(RoutePath path, GameObject go, out float a, out float b)
    {
        a = float.MaxValue; b = float.MinValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!IsSolid(r)) continue;
            Bounds bb = r.bounds;
            foreach (var p in new[] { new Vector3(bb.min.x, 0, bb.min.z), new Vector3(bb.max.x, 0, bb.max.z), new Vector3(bb.min.x, 0, bb.max.z), new Vector3(bb.max.x, 0, bb.min.z) })
            {
                float s = path.Project(p, out float lat);
                if (Mathf.Abs(lat) > path.SectionAt(s).width / 2f + 3f) continue;
                a = Mathf.Min(a, s); b = Mathf.Max(b, s);
            }
        }
        return b >= a;
    }

    private static float TopOf(GameObject go)
    {
        float top = 0f;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (IsSolid(r)) top = Mathf.Max(top, r.bounds.max.y);
        return top;
    }

    private static float MinY(Transform t)
    {
        float min = float.MaxValue;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (IsSolid(r)) min = Mathf.Min(min, r.bounds.min.y);
        return min == float.MaxValue ? t.position.y : min;
    }

    // Particle renderers report bounds at the origin when idle; only real geometry counts.
    private static bool IsSolid(Renderer r) => !(r is ParticleSystemRenderer) && r.bounds.size.sqrMagnitude > 0f;

    private static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
}
