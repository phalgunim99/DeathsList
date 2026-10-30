/// <summary>Broad families of hazard. Used for tuning, spawning and telemetry.</summary>
public enum HazardArchetype
{
    OverheadDrop,
    LateralSweep,
    AreaDenial,
    FloorFailure,
    /// <summary>Comes from behind and chases along the route. Answer: keep sprinting.</summary>
    Pursuit,
    /// <summary>Disturbed in passing, fires seconds later wherever it is; can set off others.</summary>
    Cascade,
    /// <summary>Doesn't kill; pushes the player, so it's deadly only by what it pushes them into.</summary>
    Displacement,
}
