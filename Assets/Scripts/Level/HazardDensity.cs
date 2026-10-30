using System;
using UnityEngine;

/// <summary>
/// How densely the HazardSpawner fills routes. Spacing is in metres between hazards
/// (hand-placed ones included); the multiplier scales everything at once.
/// </summary>
[Serializable]
public class HazardDensity
{
    [Serializable]
    public struct RouteOverride
    {
        public RouteGroup route;
        [Tooltip("Metres between hazards on this route at multiplier 1.")]
        [Min(1f)] public float metresPerHazard;
    }

    [Tooltip("Turn procedural hazards off to play the hand-placed layout only.")]
    public bool enabled = true;
    [Tooltip("Scales density on every route: 2 = twice as many hazards.")]
    [Min(0.05f)] public float multiplier = 1f;
    [Tooltip("Metres between hazards on routes without an override.")]
    [Min(1f)] public float defaultMetresPerHazard = 10f;
    public RouteOverride[] perRoute = new RouteOverride[0];

    /// <summary>Effective metres between hazards on a route.</summary>
    public float SpacingFor(RouteGroup route)
    {
        float metres = defaultMetresPerHazard;
        if (perRoute != null)
            foreach (var o in perRoute)
                if (o.route == route && o.metresPerHazard > 0f) metres = o.metresPerHazard;
        return metres / Mathf.Max(0.05f, multiplier);
    }
}
