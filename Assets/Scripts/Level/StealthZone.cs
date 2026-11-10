using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A dark zone: a dim pocket (never pitch black) where the player counts as hidden and guards'
/// sight range drops (StealthTuning.darkZoneRange). Containment is a direct box test, so it doesn't
/// depend on trigger callbacks or physics layers.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class StealthZone : MonoBehaviour
{
    public enum Kind { DarkPocket }

    public Kind kind = Kind.DarkPocket;

    [Tooltip("Approximate light level the space was lit for: 0 = black, 1 = fully lit.")]
    [Range(0f, 1f)] public float designLightLevel = 0.15f;

    private static readonly List<StealthZone> active = new List<StealthZone>();
    private BoxCollider box;

    public static IReadOnlyList<StealthZone> Active => active;
    /// <summary>Set by PlayerStealth each frame, for highlighting in the Scene view.</summary>
    public bool PlayerInside { get; set; }

    private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    private void OnEnable()
    {
        box = GetComponent<BoxCollider>();
        active.Add(this);
    }

    private void OnDisable() => active.Remove(this);

    public bool Contains(Vector3 worldPoint)
    {
        if (box == null) box = GetComponent<BoxCollider>();
        Vector3 local = transform.InverseTransformPoint(worldPoint) - box.center;
        Vector3 half = box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    /// <summary>The first dark zone containing the point, or null.</summary>
    public static StealthZone Find(Vector3 worldPoint)
    {
        for (int i = 0; i < active.Count; i++)
            if (active[i].kind == Kind.DarkPocket && active[i].Contains(worldPoint)) return active[i];
        return null;
    }

    private void OnDrawGizmos()
    {
        var b = GetComponent<BoxCollider>();
        Gizmos.matrix = transform.localToWorldMatrix;
        bool lit = PlayerInside && Application.isPlaying;
        Gizmos.color = lit ? new Color(0.6f, 0.35f, 1f, 0.35f) : new Color(0.35f, 0.2f, 0.9f, 0.14f);
        Gizmos.DrawCube(b.center, b.size);
        Gizmos.color = lit ? new Color(0.85f, 0.7f, 1f, 1f) : new Color(0.55f, 0.4f, 1f, 0.8f);
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
