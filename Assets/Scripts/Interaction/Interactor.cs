using System;
using UnityEngine;

/// <summary>
/// Finds what the player is looking at and lets them act on it. A ray from the camera picks the target; it only
/// counts if it is within reach of the player's eyes (2.5 m) and nothing solid stands between the eyes and it, so
/// prompts never appear through walls or closed doors, nor in third person for things the camera sees past a corner.
/// Press the key to interact; actions with <see cref="IInteractable.HoldToConfirm"/> need the key held.
/// Sits on the player, next to the PlayerController.
/// </summary>
public class Interactor : MonoBehaviour
{
    [Tooltip("Defaults to the main camera.")]
    [SerializeField] private Camera viewCamera;
    [Tooltip("Furthest an interactable can be from the player's eyes, in metres.")]
    [SerializeField] private float reach = 2.5f;
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [Tooltip("Layers that are looked at and that block line of sight. Ignore Raycast (invisible stair ramps) is excluded.")]
    [SerializeField] private LayerMask layers = ~(1 << 2);
    [Tooltip("Eye height as a fraction of the controller's current height (follows crouching).")]
    [SerializeField] private float eyeHeightFraction = 0.9f;
    [Tooltip("Items that allow it (GrabbableNearby, e.g. throwables) within this distance of the player's body are " +
             "targeted without the crosshair on them, nearest first, when the crosshair isn't on anything.")]
    [SerializeField] private float grabRadius = 1.5f;

    /// <summary>When set, used as the target instead of what the camera looks at (e.g. the sign action of an open document).</summary>
    public IInteractable Focus { get; set; }
    /// <summary>What the prompt is showing, or null.</summary>
    public IInteractable Current { get; private set; }
    /// <summary>0-1 while a hold-to-confirm action is being held.</summary>
    public float HoldProgress { get; private set; }
    public float Reach => reach;
    public KeyCode InteractKey => interactKey;
    public Vector3 EyePosition => transform.position + Vector3.up * ((body != null ? body.height : 1.8f) * eyeHeightFraction);

    public event Action<IInteractable> Interacted;

    private PlayerController player;
    private CharacterController body;
    private bool waitForRelease;
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private readonly Collider[] nearby = new Collider[32];

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        body = GetComponent<CharacterController>();
    }

    private void Update() => Tick(Input.GetKeyDown(interactKey), Input.GetKey(interactKey), Time.deltaTime);

    /// <summary>One frame of targeting and input. Update feeds it the interact key; tests can drive it directly.</summary>
    public void Tick(bool pressed, bool held, float deltaTime)
    {
        bool canAct = player == null || (!player.IsDead && player.InputEnabled);
        // A full-screen UI can hand the interactor a target of its own (signing an open document); otherwise
        // nothing in the world can be used while the UI holds the input.
        var target = !canAct ? null : Focus ?? (InputLock.IsLocked ? null : FindTarget());
        if (target != Current)
        {
            Current = target;
            HoldProgress = 0f;
            // A key already down when the target appears doesn't count: the press that opened a form
            // must not run on into signing it.
            waitForRelease = held;
            pressed = false;
        }
        if (Current == null) { HoldProgress = 0f; return; }

        if (!Current.HoldToConfirm)
        {
            if (pressed) Use(Current);
            return;
        }

        // Hold to confirm: fill while held, cancel on release, and need a fresh press after it fires.
        if (!held) { HoldProgress = 0f; waitForRelease = false; return; }
        if (waitForRelease) return;
        HoldProgress += deltaTime / Mathf.Max(0.05f, Current.HoldSeconds);
        if (HoldProgress >= 1f)
        {
            HoldProgress = 0f;
            waitForRelease = true;
            Use(Current);
        }
    }

    private void Use(IInteractable target)
    {
        target.Interact(this);
        Interacted?.Invoke(target);
    }

    /// <summary>
    /// The interactable under the crosshair that the player could reach and see; failing that, the nearest
    /// grab-nearby item (see <see cref="IInteractable.GrabbableNearby"/>) within <see cref="grabRadius"/>; or null.
    /// </summary>
    public IInteractable FindTarget() => FindAimedTarget() ?? FindNearbyGrab();

    /// <summary>
    /// Nearest item that allows grabbing without aiming, within grabRadius of the player's body (feet to eyes),
    /// that can be used and that the eyes can see (so nothing is taken through a wall). Null if none.
    /// </summary>
    public IInteractable FindNearbyGrab()
    {
        if (grabRadius <= 0f) return null;
        Vector3 eye = EyePosition;
        Vector3 feet = transform.position;
        int n = Physics.OverlapCapsuleNonAlloc(feet, eye, grabRadius, nearby, layers, QueryTriggerInteraction.Collide);
        IInteractable best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var col = nearby[i];
            if (IsMine(col)) continue;
            var target = col.GetComponentInParent<IInteractable>();
            if (target == null || !target.GrabbableNearby || !target.CanInteract) continue;
            Vector3 point = ((Component)target).transform.position;
            float distance = DistanceToSegment(point, feet, eye);
            if (distance > grabRadius || distance >= bestDistance) continue;
            if (!HasLineOfSight(eye, point, (Component)target)) continue;
            best = target;
            bestDistance = distance;
        }
        return best;
    }

    private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }

    /// <summary>The interactable under the crosshair that the player could reach and see, or null.</summary>
    public IInteractable FindAimedTarget()
    {
        var cam = viewCamera != null ? viewCamera : Camera.main;
        if (cam == null) return null;
        Vector3 eye = EyePosition;
        var ray = new Ray(cam.transform.position, cam.transform.forward);
        // Far enough to get past the player from a third-person camera, plus reach.
        float maxDist = Vector3.Distance(ray.origin, eye) + reach + 0.5f;

        int n = Physics.RaycastNonAlloc(ray, hits, maxDist, layers, QueryTriggerInteraction.Collide);
        Array.Sort(hits, 0, n, HitDistance.Instance);
        for (int i = 0; i < n; i++)
        {
            var col = hits[i].collider;
            if (IsMine(col)) continue;
            var target = col.GetComponentInParent<IInteractable>();
            if (target == null)
            {
                if (col.isTrigger) continue;   // dark zones, sight volumes etc. don't block
                return null;                    // a wall, closed door or other solid in the way
            }
            if (!target.CanInteract) return null;
            if (Vector3.Distance(eye, hits[i].point) > reach) return null;
            return HasLineOfSight(eye, hits[i].point, (Component)target) ? target : null;
        }
        return null;
    }

    /// <summary>Nothing solid between the eyes and the point, other than the target itself.</summary>
    private bool HasLineOfSight(Vector3 eye, Vector3 point, Component target)
    {
        var d = point - eye;
        int n = Physics.RaycastNonAlloc(eye, d.normalized, hits, d.magnitude, layers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var col = hits[i].collider;
            if (IsMine(col) || col.transform.IsChildOf(target.transform)) continue;
            if (col.GetComponentInParent<IInteractable>() == target as IInteractable) continue;
            return false;
        }
        return true;
    }

    private bool IsMine(Collider col) => col.transform.IsChildOf(transform);

    private sealed class HitDistance : System.Collections.Generic.IComparer<RaycastHit>
    {
        public static readonly HitDistance Instance = new HitDistance();
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }
}
