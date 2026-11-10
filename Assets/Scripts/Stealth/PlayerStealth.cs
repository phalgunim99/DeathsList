using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's side of detection: hidden (inside a dark zone), light exposure, visible profile,
/// sight points for guards to raycast to, and footstep noise (radius by gait, doubled on loud surfaces).
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerStealth : MonoBehaviour
{
    public enum Gait { Still, Crouch, Walk, Run }

    [SerializeField] private StealthTuning tuning;

    public static PlayerStealth Active { get; private set; }

    public StealthTuning Tuning => tuning;
    public bool IsHidden => CurrentZone != null;
    public StealthZone CurrentZone { get; private set; }
    public bool InLight { get; private set; }
    public float LightExposure { get; private set; }
    /// <summary>Multiplier on guards' sight range and awareness rise: crouching lowers it, light raises it.</summary>
    public float Profile { get; private set; } = 1f;
    public Gait CurrentGait { get; private set; }
    /// <summary>Radius of the footstep noise the player is making right now (0 when still).</summary>
    public float NoiseRadius { get; private set; }
    public NoiseSurface Surface { get; private set; }
    public bool IsDead => controller.IsDead;
    public bool IsCrouching => controller.IsCrouching;

    private PlayerController controller;
    private Light[] lights;
    private float nextLightSample;
    private float nextStep;
    private float nextBump;
    private readonly List<Vector3> sightPoints = new List<Vector3>(2);

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        Active = this;
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
    }

    private void Start() => lights = FindObjectsByType<Light>(FindObjectsSortMode.None);

    private void Update()
    {
        if (tuning == null) return;
        var t = tuning;

        if (CurrentZone != null) CurrentZone.PlayerInside = false;
        CurrentZone = StealthZone.Find(transform.position + Vector3.up * 0.5f);
        if (CurrentZone != null) CurrentZone.PlayerInside = true;

        if (Time.time >= nextLightSample)
        {
            nextLightSample = Time.time + t.lightSampleInterval;
            LightExposure = SampleLight();
        }
        InLight = !IsHidden && LightExposure >= t.litThreshold;
        Profile = (IsCrouching ? t.crouchingProfile : t.standingProfile) * (InLight ? t.inLightMultiplier : 1f);

        UpdateNoise(t);
    }

    /// <summary>Head and chest points guards test line of sight against.</summary>
    public IReadOnlyList<Vector3> SightPoints
    {
        get
        {
            sightPoints.Clear();
            if (tuning == null) return sightPoints;
            Vector3 p = transform.position;
            sightPoints.Add(p + Vector3.up * (IsCrouching ? tuning.crouchingHeadHeight : tuning.standingHeadHeight));
            sightPoints.Add(p + Vector3.up * (IsCrouching ? tuning.crouchingChestHeight : tuning.standingChestHeight));
            return sightPoints;
        }
    }

    private void UpdateNoise(StealthTuning t)
    {
        float speed = controller.PlanarSpeed;
        if (IsDead || speed < t.stillSpeed) CurrentGait = Gait.Still;
        else if (controller.IsCrouching) CurrentGait = Gait.Crouch;
        else if (controller.IsSprinting) CurrentGait = Gait.Run;
        else CurrentGait = Gait.Walk;

        Surface = null;
        if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 0.8f, ~0, QueryTriggerInteraction.Ignore))
            Surface = hit.collider.GetComponentInParent<NoiseSurface>();

        float radius = BaseRadius(t, CurrentGait);
        if (Surface != null) radius *= t.loudSurfaceMultiplier;
        NoiseRadius = radius;

        if (CurrentGait == Gait.Still || Time.time < nextStep) return;
        nextStep = Time.time + (CurrentGait == Gait.Crouch ? t.crouchStepInterval : CurrentGait == Gait.Run ? t.runStepInterval : t.walkStepInterval);
        NoiseSystem.Emit(transform.position, radius, gameObject);
    }

    private static float BaseRadius(StealthTuning t, Gait g) => g switch
    {
        Gait.Crouch => t.crouchNoiseRadius,
        Gait.Walk => t.walkNoiseRadius,
        Gait.Run => t.runNoiseRadius,
        _ => 0f,
    };

    /// <summary>Bumping a noisy prop (a trolley) is loud: the current gait's radius on a loud surface.</summary>
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (tuning == null || Time.time < nextBump || hit.normal.y > 0.5f) return;
        var surface = hit.collider.GetComponentInParent<NoiseSurface>();
        if (surface == null || !surface.noisyToBump) return;
        nextBump = Time.time + 0.6f;
        float r = Mathf.Max(BaseRadius(tuning, CurrentGait), tuning.walkNoiseRadius) * tuning.loudSurfaceMultiplier;
        NoiseSystem.Emit(hit.point, r, gameObject);
    }

    /// <summary>
    /// Rough illuminance at chest height: inverse-square from point and spot lights in range
    /// (occlusion-tested), plus the sun if it reaches the player. Comparable to the light intensities used in the scene.
    /// </summary>
    private float SampleLight()
    {
        if (lights == null) return 0f;
        Vector3 p = transform.position + Vector3.up * 1.2f;
        float sum = 0f;
        foreach (var l in lights)
        {
            if (l == null || !l.isActiveAndEnabled || l.intensity <= 0f) continue;
            if (l.type == LightType.Directional)
            {
                if (!Physics.Raycast(p, -l.transform.forward, 80f, tuning.sightBlockers, QueryTriggerInteraction.Ignore))
                    sum += l.intensity * Mathf.Max(0f, Vector3.Dot(Vector3.up, -l.transform.forward)) * 2f;
                continue;
            }
            Vector3 to = p - l.transform.position;
            float d = to.magnitude;
            if (d > l.range) continue;
            if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, to) > l.spotAngle * 0.5f) continue;
            float falloff = 1f - Mathf.Clamp01((d / l.range - 0.8f) / 0.2f);
            float e = l.intensity / Mathf.Max(d * d, 0.25f) * falloff;
            if (e < 0.05f) continue;
            if (Physics.Linecast(l.transform.position, p, out var hit, tuning.sightBlockers, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform)) continue;
            sum += e;
        }
        return sum;
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || NoiseRadius <= 0f) return;
        Gizmos.color = Surface != null ? new Color(1f, 0.5f, 0.1f, 0.9f) : new Color(0.3f, 0.8f, 1f, 0.9f);
        DrawCircle(transform.position + Vector3.up * 0.05f, NoiseRadius);
    }

    internal static void DrawCircle(Vector3 c, float r)
    {
        const int n = 48;
        Vector3 prev = c + new Vector3(r, 0, 0);
        for (int i = 1; i <= n; i++)
        {
            float a = i * Mathf.PI * 2 / n;
            Vector3 next = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
