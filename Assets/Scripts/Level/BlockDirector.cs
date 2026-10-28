using System;
using UnityEngine;

/// <summary>
/// Block-level rules on top of GameRunner:
/// - after each leg's arm rolls, every route has at least one hazard set to arm;
/// - when the player reaches the junction, hazards get a fresh arm roll so the
///   second half can't be predicted from the first.
/// </summary>
public class BlockDirector : MonoBehaviour
{
    [SerializeField] private GameRunner runner;
    [SerializeField] private RouteGroup[] routes;
    [Tooltip("Hazards re-rolled at the junction. Leave empty for every Hazard in the scene.")]
    [SerializeField] private Hazard[] junctionRerollHazards;

    public event Action JunctionReached;

    public RouteGroup[] Routes => routes;
    public bool JunctionReachedThisLeg { get; private set; }

    private void Awake()
    {
        if (junctionRerollHazards == null || junctionRerollHazards.Length == 0)
            junctionRerollHazards = FindObjectsByType<Hazard>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        if (runner != null) runner.LegStarted += OnLegStarted;
    }

    private void OnDisable()
    {
        if (runner != null) runner.LegStarted -= OnLegStarted;
    }

    // GameRunner has already reset (and rolled) every hazard when this fires.
    private void OnLegStarted(int leg)
    {
        JunctionReachedThisLeg = false;
        ApplyGuarantees();
    }

    /// <summary>Called by the junction trigger. Re-rolls once per leg.</summary>
    public void ReachJunction()
    {
        if (JunctionReachedThisLeg || runner == null || !runner.IsLegRunning) return;
        JunctionReachedThisLeg = true;

        // Fresh roll for everything that isn't mid-warning or mid-firing; those finish
        // first rather than snapping back while the player might still see them.
        foreach (var h in junctionRerollHazards)
        {
            if (h == null) continue;
            if (h.CurrentState == Hazard.State.Dormant || h.CurrentState == Hazard.State.Spent)
                h.ResetForLeg();
        }

        ApplyGuarantees();
        JunctionReached?.Invoke();
    }

    private void ApplyGuarantees()
    {
        if (routes == null) return;
        foreach (var route in routes)
            if (route != null) route.EnsureOneWillArm();
    }
}
