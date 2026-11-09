using UnityEngine;

/// <summary>
/// Marks a volume the stealth system can query. Dark pockets are the intended hiding places:
/// dim (never pitch black) spots with cover nearby.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class StealthZone : MonoBehaviour
{
    public enum Kind { DarkPocket }

    public Kind kind = Kind.DarkPocket;

    [Tooltip("Approximate light level the space was lit for: 0 = black, 1 = fully lit.")]
    [Range(0f, 1f)] public float designLightLevel = 0.15f;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.35f, 0.2f, 0.9f, 0.18f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(0.55f, 0.4f, 1f, 0.9f);
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
