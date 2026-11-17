using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lets the player carry a few Throwables (picked up with the Interactor's Take) and throw them at what the camera
/// is aimed at. Works in first and third person: the aim point is where the camera's centre ray hits, and the
/// throw goes from the player's shoulder toward that point, lifted by a few degrees for an arc. Sits on the player.
/// Uses the legacy Input class, like PlayerController.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class ThrowCarrier : MonoBehaviour
{
    [SerializeField] private KeyCode throwKey = KeyCode.Mouse0;
    [Tooltip("How many throwables the player can carry at once.")]
    [Min(1)] [SerializeField] private int capacity = 3;
    [Tooltip("Launch speed in m/s.")]
    [Min(0f)] [SerializeField] private float throwForce = 12f;
    [Tooltip("On: the throw's arc is solved so it lands on the crosshair point (or as far as it can reach toward it). " +
             "Off: it leaves along the aim line lifted by Arc Degrees, and falls short at range.")]
    [SerializeField] private bool landAtCrosshair = true;
    [Tooltip("With Land At Crosshair off: degrees the throw is lifted above the aim line.")]
    [Range(0f, 45f)] [SerializeField] private float arcDegrees = 8f;
    [Tooltip("Furthest the aim ray looks for a target point, in metres.")]
    [SerializeField] private float aimDistance = 40f;
    [Tooltip("Layers the aim ray hits. Ignore Raycast (invisible stair ramps) is excluded.")]
    [SerializeField] private LayerMask aimLayers = ~(1 << 2);
    [Tooltip("Release height as a fraction of the controller's current height.")]
    [SerializeField] private float releaseHeightFraction = 0.8f;
    [Tooltip("Show what is carried in the corner of the screen.")]
    [SerializeField] private bool showCarried = true;

    public static ThrowCarrier Active { get; private set; }

    public int Count => carried.Count;
    public int Capacity => capacity;
    public bool HasRoom => carried.Count < capacity;
    public KeyCode ThrowKey => throwKey;
    public float ThrowForce { get => throwForce; set => throwForce = value; }

    public event Action<Throwable> PickedUp;
    public event Action<Throwable> Thrown;

    private readonly List<Throwable> carried = new List<Throwable>();
    private PlayerController player;
    private CharacterController body;
    private Collider[] ownColliders;
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private GUIStyle style;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        body = GetComponent<CharacterController>();
        ownColliders = GetComponentsInChildren<Collider>(true);
        Active = this;
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
    }

    private void Update()
    {
        if (Input.GetKeyDown(throwKey) && CanAct) Throw();
    }

    private bool CanAct => carried.Count > 0 && !player.IsDead && player.InputEnabled && !InputLock.IsLocked;

    public bool PickUp(Throwable item)
    {
        if (item == null || !HasRoom || carried.Contains(item)) return false;
        carried.Add(item);
        item.OnPickedUp();
        PickedUp?.Invoke(item);
        return true;
    }

    /// <summary>Throws the most recently picked-up item at the camera's aim point. False if nothing is carried.</summary>
    public bool Throw()
    {
        if (carried.Count == 0) return false;
        var item = carried[carried.Count - 1];
        carried.RemoveAt(carried.Count - 1);

        var cam = Camera.main;
        Vector3 aimOrigin = cam != null ? cam.transform.position : transform.position + Vector3.up * 1.6f;
        Vector3 aimForward = cam != null ? cam.transform.forward : transform.forward;
        Vector3 target = AimPoint(aimOrigin, aimForward);

        // Release from the shoulder, a little toward the target, but never inside a wall the player is facing.
        float height = body != null ? body.height : 1.8f;
        Vector3 shoulder = transform.position + Vector3.up * (height * releaseHeightFraction);
        Vector3 toTarget = target - shoulder;
        Vector3 flat = Vector3.ProjectOnPlane(toTarget, Vector3.up);
        Vector3 offset = (flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward) * 0.45f;
        Vector3 release = shoulder + offset;
        if (Physics.Linecast(shoulder, release, out var blocked, aimLayers, QueryTriggerInteraction.Ignore) && !IsMine(blocked.collider))
            release = blocked.point - offset.normalized * 0.08f;

        Vector3 dir = (target - release).sqrMagnitude > 0.0001f ? (target - release).normalized : aimForward;
        Vector3 velocity = landAtCrosshair
            ? BallisticVelocity(release, target, throwForce)
            : Vector3.RotateTowards(dir, Vector3.up, arcDegrees * Mathf.Deg2Rad, 0f) * throwForce;
        item.Launch(release, velocity, ownColliders);
        Thrown?.Invoke(item);
        return true;
    }

    /// <summary>
    /// Velocity of <paramref name="speed"/> that lands on <paramref name="target"/> from <paramref name="from"/> under
    /// gravity, taking the lower (flatter) of the two arcs. If the target is out of reach, the 45° throw toward it.
    /// </summary>
    public static Vector3 BallisticVelocity(Vector3 from, Vector3 target, float speed)
    {
        Vector3 delta = target - from;
        Vector3 flat = new Vector3(delta.x, 0f, delta.z);
        float x = flat.magnitude, y = delta.y, g = -Physics.gravity.y, v2 = speed * speed;
        if (x < 0.01f) return (y >= 0f ? Vector3.up : Vector3.down) * speed;
        Vector3 horizontal = flat / x;
        float disc = v2 * v2 - g * (g * x * x + 2f * y * v2);
        float angle = disc >= 0f
            ? Mathf.Atan((v2 - Mathf.Sqrt(disc)) / (g * x))   // low arc
            : 45f * Mathf.Deg2Rad;                            // out of reach: as far as it goes
        return (horizontal * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * speed;
    }

    /// <summary>Where the camera's centre ray first hits something solid that isn't the player.</summary>
    private Vector3 AimPoint(Vector3 origin, Vector3 forward)
    {
        int n = Physics.RaycastNonAlloc(origin, forward, hits, aimDistance, aimLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 point = origin + forward * aimDistance;
        for (int i = 0; i < n; i++)
        {
            if (IsMine(hits[i].collider) || hits[i].distance >= best) continue;
            if (hits[i].collider.GetComponentInParent<Throwable>() != null) continue;
            best = hits[i].distance;
            point = hits[i].point;
        }
        return point;
    }

    private bool IsMine(Collider c) => c.transform.IsChildOf(transform);

    private void OnGUI()
    {
        if (!showCarried || carried.Count == 0 || Event.current.type != EventType.Repaint) return;
        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
        float scale = Screen.height / 1080f;
        style.fontSize = Mathf.RoundToInt(22 * scale);
        string key = throwKey == KeyCode.Mouse0 ? "LMB" : throwKey.ToString();
        string text = $"{carried[carried.Count - 1].DisplayName} ×{carried.Count}   [{key}] throw";
        var rect = new Rect(0, 0, Screen.width - 24 * scale, Screen.height - 20 * scale);
        style.normal.textColor = new Color(0, 0, 0, 0.6f);
        GUI.Label(new Rect(rect.x + 2 * scale, rect.y + 2 * scale, rect.width, rect.height), text, style);
        style.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        GUI.Label(rect, text, style);
    }
}
