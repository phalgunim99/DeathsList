using UnityEngine;

/// <summary>
/// Base for hazards that don't kill but move the player.
/// While Firing (its "lethal" window, here meaning active), a player inside the area is
/// pushed in a fixed direction and loses most of their steering. It's deadly only by what
/// it pushes them into. It has no kill volume of its own.
/// The survival validator models the push: on active cells the simulated player's
/// sideways movement is forced, and a layout where that leads only to death fails.
/// </summary>
public abstract class DisplacementHazard : Hazard
{
    [Header("Displacement")]
    [Tooltip("Trigger covering the affected ground.")]
    [SerializeField] private Collider area;
    [Tooltip("Push direction in this object's local space.")]
    [SerializeField] private Vector3 pushDirection = Vector3.right;
    [Tooltip("Push speed in m/s.")]
    [SerializeField] private float pushSpeed = 3f;
    [Tooltip("How much steering the player keeps while pushed (0 none, 1 full).")]
    [Range(0f, 1f)]
    [SerializeField] private float steering = 0.08f;

    private PlayerController player;
    private Collider playerCollider;

    public override HazardArchetype Archetype => HazardArchetype.Displacement;
    public Collider Area => area;
    public Vector3 PushWorld => transform.TransformDirection(pushDirection).normalized * pushSpeed;
    public bool IsActive => IsLethal; // "lethal" window = active window for a non-lethal hazard

    protected override void Awake()
    {
        player = FindFirstObjectByType<PlayerController>();
        if (player != null) playerCollider = player.GetComponent<CharacterController>();
        if (area != null) area.isTrigger = true;
        base.Awake();
    }

    private void FixedUpdate()
    {
        if (!IsActive || player == null || player.IsDead) return;
        if (VolumeOverlap.Contains(area, playerCollider))
        {
            player.ApplySlide(PushWorld, steering, 0.15f);
            WhilePushing();
        }
    }

    /// <summary>Every physics step a player is being pushed.</summary>
    protected virtual void WhilePushing() { }
}
