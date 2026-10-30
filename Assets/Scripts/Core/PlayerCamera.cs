using UnityEngine;

/// <summary>
/// Over-the-shoulder orbit camera with mouse look and simple wall collision.
/// Pitch is measured in degrees with positive meaning "looking up".
/// Uses the legacy Input Manager.
/// </summary>
public class PlayerCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [Tooltip("Height above the target's origin that the camera orbits around.")]
    [SerializeField] private float pivotHeight = 1.6f;
    [Tooltip("Sideways offset; positive puts the camera over the right shoulder.")]
    [SerializeField] private float shoulderOffset = 0.6f;
    [SerializeField] private float distance = 3.5f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 3f;
    [SerializeField] private bool invertY = false;
    [Tooltip("Lowest pitch (looking down).")]
    [SerializeField] private float minPitch = -35f;
    [Tooltip("Highest pitch (looking up). Keep this high so the player can see things overhead.")]
    [SerializeField] private float maxPitch = 70f;
    [SerializeField] private bool lockCursor = true;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField] private float collisionRadius = 0.25f;
    [Tooltip("Closest the camera may get to the pivot when pushed in by a wall.")]
    [SerializeField] private float minDistance = 0.4f;
    [Tooltip("How quickly the camera moves back out after an obstruction clears.")]
    [SerializeField] private float returnSpeed = 6f;

    private float yaw;
    private float pitch;
    private float currentDistance;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    public float Yaw => yaw;
    public float Pitch => pitch;

    private void Start()
    {
        if (target != null)
            yaw = target.eulerAngles.y;
        currentDistance = distance;

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        float pitchInput = Input.GetAxis("Mouse Y") * mouseSensitivity;
        pitch += invertY ? -pitchInput : pitchInput;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        // Unity's X rotation is positive-down, so negate to make positive pitch look up.
        Quaternion rotation = Quaternion.Euler(-pitch, yaw, 0f);

        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Vector3 shoulder = pivot + rotation * Vector3.right * shoulderOffset;

        // Keep the shoulder offset itself from poking through a wall beside the player.
        shoulder = pivot + (shoulder - pivot).normalized * CastDistance(pivot, shoulder - pivot, shoulderOffset);

        Vector3 back = rotation * Vector3.back;
        float allowed = CastDistance(shoulder, back, distance);

        // Snap in immediately when blocked, ease back out when clear.
        currentDistance = allowed < currentDistance
            ? allowed
            : Mathf.MoveTowards(currentDistance, allowed, returnSpeed * Time.deltaTime);

        transform.SetPositionAndRotation(shoulder + back * currentDistance, rotation);
        ApplyShake();
    }

    // ---- Camera shake (e.g. something heavy coming from behind) ----

    private float shakeAmplitude;
    private float shakeUntil;
    private float shakeDuration = 1f;

    /// <summary>Shakes the camera for <paramref name="duration"/> seconds, fading out. Stronger requests win.</summary>
    public void AddShake(float amplitude, float duration)
    {
        float remaining = Mathf.Max(0f, shakeUntil - Time.time);
        float current = remaining > 0f ? shakeAmplitude * remaining / shakeDuration : 0f;
        if (amplitude < current) return;
        shakeAmplitude = amplitude;
        shakeDuration = Mathf.Max(0.01f, duration);
        shakeUntil = Time.time + duration;
    }

    public float CurrentShake => Time.time < shakeUntil ? shakeAmplitude * (shakeUntil - Time.time) / shakeDuration : 0f;

    private void ApplyShake()
    {
        float amount = CurrentShake;
        if (amount <= 0f) return;
        float t = Time.time * 22f;
        Vector3 offset = new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * 2f * amount;
        transform.position += transform.rotation * offset;
        transform.rotation *= Quaternion.Euler(offset.y * 6f, offset.x * 6f, 0f);
    }

    /// <summary>How far a sphere can travel from origin along direction before hitting level geometry.</summary>
    private float CastDistance(Vector3 origin, Vector3 direction, float maxDistance)
    {
        if (maxDistance <= 0f || direction.sqrMagnitude < 0.0001f)
            return maxDistance;

        int count = Physics.SphereCastNonAlloc(origin, collisionRadius, direction.normalized, hits,
            maxDistance, collisionMask, QueryTriggerInteraction.Ignore);

        float nearest = maxDistance;
        for (int i = 0; i < count; i++)
        {
            // Ignore the player's own colliders.
            if (hits[i].collider.transform.IsChildOf(target)) continue;
            // Distance 0 means the sphere started overlapping something; skip it rather than collapse.
            if (hits[i].distance <= 0f) continue;
            nearest = Mathf.Min(nearest, hits[i].distance);
        }
        return Mathf.Max(nearest, Mathf.Min(minDistance, maxDistance));
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
