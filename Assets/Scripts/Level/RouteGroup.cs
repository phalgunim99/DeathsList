using UnityEngine;

/// <summary>
/// The hazards along one route. Can guarantee that at least one of them will arm,
/// so no route is ever a safe choice.
/// </summary>
public class RouteGroup : MonoBehaviour
{
    [SerializeField] private string displayName = "Route";
    [SerializeField] private Hazard[] hazards;
    [Tooltip("After each arm roll, make sure at least one hazard on this route will arm.")]
    [SerializeField] private bool guaranteeOneArmed = true;
    [Tooltip("Safety cap on re-rolls when forcing a hazard to arm.")]
    [SerializeField] private int maxRerolls = 64;

    public string DisplayName => displayName;
    public Hazard[] Hazards => hazards;

    /// <summary>Adds hazards placed at runtime (e.g. by the HazardSpawner) to this route.</summary>
    public void AddHazards(System.Collections.Generic.IEnumerable<Hazard> extra)
    {
        var list = new System.Collections.Generic.List<Hazard>(hazards ?? new Hazard[0]);
        list.AddRange(extra);
        hazards = list.ToArray();
    }

    /// <summary>Removes hazards (e.g. a rejected procedural layout).</summary>
    public void RemoveHazards(System.Collections.Generic.ICollection<Hazard> remove)
    {
        var list = new System.Collections.Generic.List<Hazard>(hazards ?? new Hazard[0]);
        list.RemoveAll(h => h == null || remove.Contains(h));
        hazards = list.ToArray();
    }

    /// <summary>Number of dormant hazards on this route that won their arm roll.</summary>
    public int ArmedCount()
    {
        int n = 0;
        foreach (var h in hazards)
            if (h != null && h.CurrentState == Hazard.State.Dormant && h.WillArmThisLeg) n++;
        return n;
    }

    /// <summary>
    /// If no dormant hazard on this route is set to arm, picks one at random and
    /// re-rolls it (through the normal ResetForLeg) until it is.
    /// </summary>
    public void EnsureOneWillArm()
    {
        if (!guaranteeOneArmed || hazards == null || hazards.Length == 0) return;
        if (ArmedCount() > 0) return;

        // Pick a random dormant hazard that can arm at all.
        int candidates = 0;
        foreach (var h in hazards)
            if (h != null && h.CurrentState == Hazard.State.Dormant && h.ArmChance > 0f) candidates++;
        if (candidates == 0)
        {
            Debug.LogWarning($"{displayName}: no hazard can arm (all armChance 0 or mid-cycle); route may be safe.", this);
            return;
        }

        int pick = Random.Range(0, candidates);
        foreach (var h in hazards)
        {
            if (h == null || h.CurrentState != Hazard.State.Dormant || h.ArmChance <= 0f) continue;
            if (pick-- > 0) continue;

            for (int i = 0; i < maxRerolls && !h.WillArmThisLeg; i++)
                h.ResetForLeg();
            if (!h.WillArmThisLeg)
                Debug.LogWarning($"{displayName}: couldn't force {h.name} to arm in {maxRerolls} re-rolls.", this);
            return;
        }
    }
}
