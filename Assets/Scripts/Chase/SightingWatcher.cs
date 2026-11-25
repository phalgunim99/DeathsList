using UnityEngine;

/// <summary>
/// One of the three optional sightings. Sets its flag, silently, once the player has held a clear look at the
/// target: standing in one of the regions (close to danger), the target within range, near the centre of the
/// camera's view, in line of sight from his eyes, for a moment. Nothing on screen acknowledges it.
/// Targets are fixed transforms, or every hunter (at targetOffset: the chest, for the missing radio) when <see cref="watchHunters"/> is set.
/// </summary>
public class SightingWatcher : MonoBehaviour
{
    [Tooltip("Flag id to set, e.g. saw_laptop_taken.")]
    [SerializeField] private string flagId;
    [SerializeField] private Bounds[] regions = new Bounds[0];
    [SerializeField] private Transform[] targets = new Transform[0];
    [SerializeField] private bool watchHunters;
    [Tooltip("Added to each target's position (e.g. up to a hunter's chest).")]
    [SerializeField] private Vector3 targetOffset;
    [Tooltip("Only counts while this object is active (the laptop in his hands, the car still there).")]
    [SerializeField] private GameObject requireActive;
    [SerializeField] private float maxDistance = 30f;
    [Tooltip("Degrees from the centre of the camera's view.")]
    [SerializeField] private float maxAngle = 18f;
    [SerializeField] private float dwellSeconds = 0.6f;
    [SerializeField] private LayerMask blockers = ~((1 << 1) | (1 << 2));

    public bool Seen { get; private set; }
    private float dwell;
    private PlayerController player;
    private BoolFlag flag;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        flag = Flags.Find(flagId) as BoolFlag;
        if (flag == null) Debug.LogError($"[Sighting] '{flagId}' is not a bool flag.", this);
    }

    // Unsubscribed on disable: the chase can be loaded again from the title screen, and a static event would
    // otherwise keep every previous run's watchers alive.
    private void OnEnable() => ChaseDirector.Restarted += OnRestarted;
    private void OnDisable() => ChaseDirector.Restarted -= OnRestarted;

    private void OnRestarted(int checkpoint)
    {
        if (flag != null) Seen = GameState.Get(flag);
        dwell = 0f;
    }

    private void Update()
    {
        if (flag == null || player == null || player.IsDead) return;
        if (GameState.Get(flag)) { Seen = true; return; }
        Seen = false;
        if (requireActive != null && !requireActive.activeInHierarchy) { dwell = 0f; return; }
        Vector3 body = player.transform.position + Vector3.up * 0.9f;
        bool inRegion = false;
        foreach (var r in regions) if (r.Contains(body)) { inRegion = true; break; }
        if (!inRegion) { dwell = 0f; return; }

        bool looking = false;
        if (watchHunters) { foreach (var h in HunterBrain.All) if (Sees(h.transform)) { looking = true; break; } }
        else foreach (var t in targets) if (t != null && t.gameObject.activeInHierarchy && Sees(t)) { looking = true; break; }

        dwell = looking ? dwell + Time.deltaTime : Mathf.Max(0f, dwell - Time.deltaTime * 2f);
        if (dwell >= dwellSeconds) GameState.Set(flag, true);
    }

    private bool Sees(Transform target)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        Vector3 p = target.position + targetOffset;
        var pc = player.GetComponent<CharacterController>();
        Vector3 eye = player.transform.position + Vector3.up * (pc != null ? pc.height * 0.9f : 1.6f);
        if (Vector3.Distance(eye, p) > maxDistance) return false;
        if (Vector3.Angle(cam.transform.forward, p - cam.transform.position) > maxAngle) return false;
        if (Physics.Linecast(eye, p, out var hit, blockers, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(target) && !hit.transform.IsChildOf(target.root) && !hit.transform.IsChildOf(player.transform))
            return false;
        return true;
    }
}
