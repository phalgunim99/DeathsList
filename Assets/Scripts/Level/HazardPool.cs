using System;
using UnityEngine;

/// <summary>
/// The hazards the spawner can place, as template prefabs made from hand-built hazards
/// (so every tell and arming cue is exactly as designed). Each template is authored in
/// a route-local frame: origin on the route's centreline, +Z along the direction of travel.
/// </summary>
[CreateAssetMenu(menuName = "Deaths List/Hazard Pool")]
public class HazardPool : ScriptableObject
{
    /// <summary>What a hazard occupies, for stacking: floor and overhead can share a stretch; a sweep can't.</summary>
    public enum Layer { Floor, Overhead, Sweep }

    [Serializable]
    public class Entry
    {
        public string label;
        public GameObject prefab;
        [Min(0f)] public float weight = 1f;

        [Header("Fit")]
        [Tooltip("Street width the template was built for.")]
        public float templateWidth = 5f;
        [Tooltip("Attached to one wall, so it can be used in a wider street by sliding it to that wall.")]
        public bool wallAttached;
        [Tooltip("Which wall, in the template frame: -1 left, +1 right.")]
        public int wallSide = -1;
        [Tooltip("Length along the route it occupies, tells included.")]
        public float footprintLength = 4f;
        [Tooltip("Highest point of the template; must fit under the route's ceiling.")]
        public float topHeight = 4f;
        public Layer layer = Layer.Floor;
        [Tooltip("The template carries its own arming volume (e.g. a grate that arms when stepped on).")]
        public bool hasOwnArming;
        [Tooltip("Can be mirrored to the other side of the street.")]
        public bool mirrorable = true;
        [Tooltip("Max metres the elevated parts may be raised (0 = fixed height).")]
        public float heightJitter;

        public bool FitsRoute(float width, float ceiling)
        {
            if (prefab == null || weight <= 0f) return false;
            if (topHeight > ceiling - 0.1f) return false;
            bool sameWidth = Mathf.Abs(width - templateWidth) < 0.3f;
            return sameWidth || wallAttached;
        }
    }

    public Entry[] entries = new Entry[0];
}
