using UnityEngine;

/// <summary>
/// Marks a loud surface (wet concrete, steel panels, trolleys). Footsteps on it, or bumping into it,
/// are multiplied by StealthTuning.loudSurfaceMultiplier.
/// </summary>
public class NoiseSurface : MonoBehaviour
{
    [Tooltip("Shown in the debug readout.")]
    public string label = "loud surface";
    [Tooltip("Bumping into this (not just walking on it) makes noise, e.g. trolleys.")]
    public bool noisyToBump;
}
