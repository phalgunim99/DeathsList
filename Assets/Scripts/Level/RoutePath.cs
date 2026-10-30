using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>
/// A route through the block as a spline from spawn to exit, with a width and ceiling
/// per section (one section per pair of knots) and a flag for where hazards may be
/// spawned. Knots are treated as a polyline (the block's streets are straight runs).
/// Used by the HazardSpawner to place hazards and by the survival validator.
/// </summary>
[RequireComponent(typeof(SplineContainer))]
public class RoutePath : MonoBehaviour
{
    [Serializable]
    public struct Section
    {
        [Tooltip("Walkable width of this stretch, wall to wall.")]
        public float width;
        [Tooltip("Clear height (roof underside). Use a large value for open sky.")]
        public float ceiling;
        [Tooltip("May the spawner place hazards here?")]
        public bool spawnable;
    }

    [SerializeField] private RouteGroup route;
    [Tooltip("A complete spawn-to-exit route, checked by the survival validator. Off for partial paths used only for spawning (e.g. the shared final run).")]
    [SerializeField] private bool fullRoute = true;
    [Tooltip("One per spline segment (knot i to knot i+1).")]
    [SerializeField] private Section[] sections;

    private Vector3[] points;
    private float[] cumulative;

    public RouteGroup Route => route;
    public bool IsFullRoute => fullRoute;
    public string DisplayName => route != null ? route.DisplayName : name;

    public float Length { get { Build(); return cumulative[cumulative.Length - 1]; } }
    public int KnotCount { get { Build(); return points.Length; } }
    public float KnotS(int i) { Build(); return cumulative[i]; }
    public Vector3 Knot(int i) { Build(); return points[i]; }

    /// <summary>Re-reads the spline. Call after editing knots.</summary>
    public void Rebuild()
    {
        var container = GetComponent<SplineContainer>();
        var spline = container.Spline;
        int n = spline.Count;
        points = new Vector3[n];
        cumulative = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 p = container.transform.TransformPoint((Vector3)spline[i].Position);
            p.y = 0f;
            points[i] = p;
            cumulative[i] = i == 0 ? 0f : cumulative[i - 1] + Vector3.Distance(points[i - 1], p);
        }
    }

    private void Build()
    {
        if (points == null || points.Length < 2) Rebuild();
    }

    private void OnValidate() => points = null;

    public int SegmentAt(float s)
    {
        Build();
        for (int i = 0; i < points.Length - 2; i++)
            if (s < cumulative[i + 1]) return i;
        return points.Length - 2;
    }

    public Section SectionAt(float s)
    {
        int i = SegmentAt(s);
        return sections != null && i < sections.Length ? sections[i] : new Section { width = 4f, ceiling = 30f, spawnable = false };
    }

    public Vector3 PointAt(float s)
    {
        Build();
        int i = SegmentAt(s);
        float segLen = cumulative[i + 1] - cumulative[i];
        float t = segLen > 0f ? Mathf.Clamp01((s - cumulative[i]) / segLen) : 0f;
        return Vector3.Lerp(points[i], points[i + 1], t);
    }

    public Vector3 TangentAt(float s)
    {
        Build();
        int i = SegmentAt(s);
        return (points[i + 1] - points[i]).normalized;
    }

    /// <summary>Unit vector to the right of the direction of travel.</summary>
    public Vector3 RightAt(float s) => Vector3.Cross(Vector3.up, TangentAt(s));

    /// <summary>Closest distance along the path to a world point, plus its signed offset (right is positive).</summary>
    public float Project(Vector3 p, out float lateral)
    {
        Build();
        p.y = 0f;
        float bestS = 0f, bestD = float.MaxValue;
        lateral = 0f;
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector3 a = points[i], b = points[i + 1];
            Vector3 ab = b - a;
            float len = ab.magnitude;
            if (len < 0.0001f) continue;
            Vector3 dir = ab / len;
            float t = Mathf.Clamp(Vector3.Dot(p - a, dir), 0f, len);
            Vector3 q = a + dir * t;
            float d = (p - q).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                bestS = cumulative[i] + t;
                lateral = Vector3.Dot(p - q, Vector3.Cross(Vector3.up, dir));
            }
        }
        return bestS;
    }

    /// <summary>Does the path change direction at this knot?</summary>
    public bool IsTurn(int knot)
    {
        Build();
        if (knot <= 0 || knot >= points.Length - 1) return false;
        Vector3 a = (points[knot] - points[knot - 1]).normalized;
        Vector3 b = (points[knot + 1] - points[knot]).normalized;
        return Vector3.Angle(a, b) > 10f;
    }

    /// <summary>
    /// Stretches of path where hazards may be spawned: spawnable sections, trimmed back
    /// from corners (so a straight template never clips a turn) and from section ends.
    /// </summary>
    public List<Vector2> SpawnIntervals(float cornerClearance)
    {
        Build();
        var result = new List<Vector2>();
        if (sections == null) return result;
        for (int i = 0; i < points.Length - 1 && i < sections.Length; i++)
        {
            if (!sections[i].spawnable) continue;
            float w = sections[i].width;
            float a = cumulative[i] + (IsTurn(i) ? w / 2f + cornerClearance : 0.5f);
            float b = cumulative[i + 1] - (IsTurn(i + 1) ? w / 2f + cornerClearance : 0.5f);
            if (b - a > 1f) result.Add(new Vector2(a, b));
        }
        return result;
    }

    /// <summary>Where the spawnable part of the route begins (the route's mouth).</summary>
    public float SpawnStart
    {
        get
        {
            Build();
            if (sections != null)
                for (int i = 0; i < sections.Length && i < points.Length - 1; i++)
                    if (sections[i].spawnable) return cumulative[i];
            return 0f;
        }
    }

    private void OnDrawGizmos()
    {
        var container = GetComponent<SplineContainer>();
        if (container == null || container.Spline == null || container.Spline.Count < 2) return;
        Rebuild();
        for (int i = 0; i < points.Length - 1; i++)
        {
            bool spawn = sections != null && i < sections.Length && sections[i].spawnable;
            Gizmos.color = spawn ? new Color(1f, 0.4f, 0.8f) : new Color(0.6f, 0.6f, 0.6f);
            Gizmos.DrawLine(points[i] + Vector3.up * 0.1f, points[i + 1] + Vector3.up * 0.1f);
        }
    }
}
