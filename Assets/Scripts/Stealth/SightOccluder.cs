using UnityEngine;

/// <summary>
/// Something guards can partly see through: railings, safety netting, chain-link, glass.
/// Lives on a partial-occluder layer (TransparentFX) so it never fully blocks a sight ray;
/// each one a ray crosses multiplies visibility by its kind's transmission in StealthTuning.
/// </summary>
public class SightOccluder : MonoBehaviour
{
    public enum Kind { Railing, Net, Fence, Glass, FrostedGlass }

    public Kind kind = Kind.Railing;
}
