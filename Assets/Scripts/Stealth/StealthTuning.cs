using UnityEngine;

/// <summary>
/// Every detection number in one asset, shared by all guards and the player, so it can be tuned
/// live in the Inspector (Play mode edits stick). Defaults are the design document's starting values.
/// </summary>
[CreateAssetMenu(menuName = "Deaths List/Stealth Tuning", fileName = "StealthTuning")]
public class StealthTuning : ScriptableObject
{
    [Header("Vision cone")]
    [Tooltip("Sight range in metres for a normally visible player.")]
    public float viewRange = 10f;
    [Tooltip("Total horizontal field of view in degrees.")]
    public float viewAngle = 60f;
    [Tooltip("Total vertical field of view in degrees, centred on the horizon. Lets floor guards see gantries and vice versa.")]
    public float verticalViewAngle = 40f;
    [Tooltip("Height of the guard's eyes above their feet.")]
    public float eyeHeight = 1.65f;
    [Tooltip("Sight range when the player is inside a dark zone.")]
    public float darkZoneRange = 3f;
    [Tooltip("What fully blocks line of sight. Glass, chain-link, nets and railing volumes sit on TransparentFX so they don't.")]
    public LayerMask sightBlockers = ~((1 << 1) | (1 << 2));

    [Header("Focal vs peripheral")]
    [Tooltip("Awareness rise multiplier at the very edge of the cone (1 at the centre).")]
    [Range(0f, 1f)] public float peripheralMultiplier = 0.3f;
    [Tooltip("Shape of the falloff from centre to edge: higher keeps the centre strong for longer.")]
    public float focalExponent = 1.5f;

    [Header("Partial occluders (railings, netting, fences, glass)")]
    [Tooltip("Layers holding SightOccluder volumes; rays pass through them but lose visibility.")]
    public LayerMask partialOccluders = 1 << 1;
    [Range(0f, 1f)] public float railingTransmission = 0.6f;
    [Range(0f, 1f)] public float netTransmission = 0.5f;
    [Range(0f, 1f)] public float fenceTransmission = 0.85f;
    [Range(0f, 1f)] public float glassTransmission = 1f;
    [Range(0f, 1f)] public float frostedGlassTransmission = 0.15f;
    [Tooltip("Below this visibility the player isn't seen at all.")]
    [Range(0f, 1f)] public float minVisibility = 0.1f;

    [Header("Performance")]
    [Tooltip("Seconds between a guard's line-of-sight checks (staggered across guards). Awareness still integrates every frame.")]
    public float sightCheckInterval = 0.1f;
    [Tooltip("Guards only raycast when the player is within their range plus this margin.")]
    public float sightCheckMargin = 2f;

    [Header("Player profile (scales sight range and how fast awareness rises)")]
    public float standingProfile = 1f;
    public float crouchingProfile = 0.6f;
    [Tooltip("Multiplier while the player stands in light.")]
    public float inLightMultiplier = 1.25f;
    [Tooltip("Light exposure above this counts as standing in light.")]
    public float litThreshold = 0.9f;
    [Tooltip("Seconds between light exposure samples.")]
    public float lightSampleInterval = 0.2f;
    public float standingHeadHeight = 1.6f;
    public float standingChestHeight = 1.25f;
    public float crouchingHeadHeight = 1.0f;
    public float crouchingChestHeight = 0.7f;

    [Header("Awareness (0 to 1)")]
    [Tooltip("Seconds of continuous, centred sight to go from 0 to caught at close range (profile 1).")]
    public float secondsToCatchClose = 2f;
    [Tooltip("Seconds of continuous, centred sight to go from 0 to caught at the edge of sight range.")]
    public float secondsToCatchAtMaxRange = 8f;
    [Tooltip("Distance that counts as close: the fastest rise applies inside it.")]
    public float closeDistance = 2f;
    [Tooltip("Awareness lost per second while patrolling with the player out of sight.")]
    public float decayPerSecond = 0.15f;
    [Tooltip("Slower decay while investigating or searching, so breaking sight buys time rather than erasing the encounter.")]
    public float searchDecayPerSecond = 0.04f;
    [Tooltip("Awareness at which a guard stops to investigate.")]
    public float investigateThreshold = 0.5f;
    [Tooltip("Awareness at which the player is caught.")]
    public float caughtThreshold = 1f;

    [Header("Investigating and searching")]
    [Tooltip("Seconds spent searching at the last known position before resuming patrol.")]
    public float investigateSeconds = 4.5f;
    [Tooltip("Seconds spent searching at a noise before resuming patrol.")]
    public float searchLookSeconds = 3f;
    [Tooltip("Directions looked in while searching (2 or 3 reads best).")]
    [Range(1, 5)] public int searchLookDirections = 3;
    [Tooltip("Degrees between search look directions.")]
    public float searchLookSpread = 75f;
    public float investigateWalkSpeed = 1.2f;
    public float searchWalkSpeed = 1.5f;
    public float turnSpeed = 220f;
    [Tooltip("Targets more than this far above or below the guard are looked at, not walked to.")]
    public float maxFloorDifference = 1.2f;

    [Header("Guard-to-guard alert")]
    public bool alertEnabled = true;
    [Tooltip("Guards within this distance of a guard who reaches full awareness are alerted.")]
    public float alertRadius = 15f;
    [Tooltip("Awareness alerted guards are raised to (investigating, not caught).")]
    [Range(0f, 1f)] public float alertAwareness = 0.5f;
    public float alertWalkSpeed = 1.8f;

    [Header("Caught")]
    [Tooltip("Seconds player input is locked and guards are frozen after a catch.")]
    public float caughtFreezeSeconds = 1.5f;
    [Tooltip("Awareness the catching guard drops to once the freeze ends (no consequence is implemented here).")]
    [Range(0f, 1f)] public float awarenessAfterCatch = 0f;

    [Header("Hearing")]
    [Tooltip("Scales every noise radius as heard by guards.")]
    public float hearingSensitivity = 1f;

    [Header("Player noise")]
    public float crouchNoiseRadius = 1f;
    public float walkNoiseRadius = 3f;
    public float runNoiseRadius = 8f;
    [Tooltip("Multiplier on loud surfaces: wet concrete, steel panels, trolleys.")]
    public float loudSurfaceMultiplier = 2f;
    [Tooltip("Seconds between footstep noise events while moving.")]
    public float crouchStepInterval = 0.6f;
    public float walkStepInterval = 0.45f;
    public float runStepInterval = 0.3f;
    [Tooltip("Below this planar speed the player counts as standing still (no noise).")]
    public float stillSpeed = 0.2f;

    public float Transmission(SightOccluder.Kind kind) => kind switch
    {
        SightOccluder.Kind.Railing => railingTransmission,
        SightOccluder.Kind.Net => netTransmission,
        SightOccluder.Kind.Fence => fenceTransmission,
        SightOccluder.Kind.FrostedGlass => frostedGlassTransmission,
        _ => glassTransmission,
    };
}
