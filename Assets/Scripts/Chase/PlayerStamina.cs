using UnityEngine;

/// <summary>
/// Adrian's wind: forty, an office job, a pint inside him. Invisible to the player; heard in his breathing.
///   Sprinting drains it (full to empty in <see cref="sprintSeconds"/>).
///   Empty, he can only manage a laboured jog (<see cref="exhaustedSpeed"/>, slower than any of them) until it has
///   come back to <see cref="recoverTo"/>.
///   It recovers only while walking, crouching or standing still, at <see cref="recoverRatio"/> of the drain rate.
///   Vaults and climbs take a chunk.
/// Applied through PlayerController.SpeedCap; nothing else about the controller changes.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerStamina : MonoBehaviour
{
    [SerializeField] private float sprintSeconds = 14f;
    [Tooltip("Recovery rate as a fraction of the drain rate (0.5: twice as long to recover as to spend).")]
    [SerializeField] private float recoverRatio = 0.5f;
    [Tooltip("Ground speed while exhausted: a laboured jog (walk is 3, sprint 6.5, a hunter running 6).")]
    [SerializeField] private float exhaustedSpeed = 3.4f;
    [Tooltip("Once empty, sprinting comes back only when stamina has recovered to this.")]
    [SerializeField] private float recoverTo = 0.3f;
    [SerializeField] private float vaultCost = 0.1f;
    [SerializeField] private float climbCost = 0.18f;

    public static PlayerStamina Active { get; private set; }
    /// <summary>0 empty to 1 full.</summary>
    public float Stamina { get; private set; } = 1f;
    public bool Exhausted { get; private set; }
    /// <summary>Times he has run himself to empty.</summary>
    public int TimesEmptied { get; private set; }
    /// <summary>Times he has tried to sprint while exhausted (each separate attempt).</summary>
    public int SprintsOnEmpty { get; private set; }
    /// <summary>Longest unbroken sprint so far, in seconds.</summary>
    public float LongestSprint { get; private set; }

    private PlayerController player;
    private float sprintRun;
    private bool tryingOnEmpty;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        Active = this;
    }

    private void OnDestroy() { if (Active == this) Active = null; }
    private void OnEnable() => TraversalLink.Used += OnLinkUsed;
    private void OnDisable() => TraversalLink.Used -= OnLinkUsed;

    /// <summary>Back to full (a restart from a checkpoint: he has had a moment).</summary>
    public void Refill(float to = 1f)
    {
        Stamina = to;
        Exhausted = false;
        player.SpeedCap = float.PositiveInfinity;
    }

    private void OnLinkUsed(TraversalLink link)
    {
        if (link.LinkMode == TraversalLink.Mode.Vault || link.Kind == "scaffold")
            Spend(link.Prompt == "Climb" || link.Kind == "scaffold" ? climbCost : vaultCost);
    }

    private void Spend(float amount)
    {
        Stamina = Mathf.Max(0f, Stamina - amount);
        if (Stamina <= 0f && !Exhausted) Empty();
    }

    private void Empty()
    {
        Exhausted = true;
        TimesEmptied++;
        player.SpeedCap = exhaustedSpeed;
    }

    private void Update()
    {
        if (player.IsDead) return;
        float dt = Time.deltaTime;
        float speed = player.PlanarSpeed;
        bool sprinting = player.IsSprinting && speed > player.WalkSpeed + 0.3f;

        if (sprinting && !Exhausted)
        {
            Spend(dt / sprintSeconds);
            sprintRun += dt;
            LongestSprint = Mathf.Max(LongestSprint, sprintRun);
        }
        else sprintRun = 0f;

        // Trying to sprint on empty: one count per attempt (key held while moving).
        bool tryingNow = Exhausted && player.IsSprinting && speed > 0.5f;
        if (tryingNow && !tryingOnEmpty) SprintsOnEmpty++;
        tryingOnEmpty = tryingNow;

        // Recovers only at a walk or slower, not while jogging or sprinting.
        if (!player.IsSprinting && speed <= player.WalkSpeed + 0.2f)
            Stamina = Mathf.Min(1f, Stamina + dt / sprintSeconds * recoverRatio);

        if (Exhausted && Stamina >= recoverTo)
        {
            Exhausted = false;
            player.SpeedCap = float.PositiveInfinity;
        }
    }
}
