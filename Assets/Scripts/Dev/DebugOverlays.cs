using UnityEngine;

/// <summary>
/// Which development overlays are showing. All off by default, in every scene, whatever the scenes have serialized:
/// a player never sees them. In the Editor and development builds F1 toggles the stealth readout and F2 the
/// objective line; in a release build the keys do nothing.
/// </summary>
public static class DebugOverlays
{
    public static bool StealthReadout;
    public static bool ObjectiveLine;

    /// <summary>True in the Editor and development builds, where the toggle keys work.</summary>
    public static bool TogglesAllowed => Application.isEditor || Debug.isDebugBuild;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { StealthReadout = false; ObjectiveLine = false; }
}
