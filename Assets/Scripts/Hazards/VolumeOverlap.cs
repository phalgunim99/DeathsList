using UnityEngine;

/// <summary>
/// Checks whether a collider is inside a trigger volume (box or sphere) right now.
/// Used instead of OnTriggerStay so the answer is exact at the moment it's asked
/// and doesn't go stale when the player is teleported on respawn.
/// </summary>
public static class VolumeOverlap
{
    private static readonly Collider[] Buffer = new Collider[32];

    public static bool Contains(Collider volume, Collider target)
    {
        if (volume == null || target == null || !volume.enabled || !target.enabled)
            return false;

        Transform t = volume.transform;
        int count;
        switch (volume)
        {
            case BoxCollider box:
            {
                Vector3 scale = t.lossyScale;
                Vector3 halfExtents = new Vector3(
                    Mathf.Abs(box.size.x * scale.x),
                    Mathf.Abs(box.size.y * scale.y),
                    Mathf.Abs(box.size.z * scale.z)) * 0.5f;
                count = Physics.OverlapBoxNonAlloc(t.TransformPoint(box.center), halfExtents, Buffer,
                    t.rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);
                break;
            }
            case SphereCollider sphere:
            {
                Vector3 s = t.lossyScale;
                float radius = sphere.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                count = Physics.OverlapSphereNonAlloc(t.TransformPoint(sphere.center), radius, Buffer,
                    Physics.AllLayers, QueryTriggerInteraction.Collide);
                break;
            }
            default:
                // Fall back to bounds for other shapes.
                return volume.bounds.Intersects(target.bounds);
        }

        for (int i = 0; i < count; i++)
            if (Buffer[i] == target) return true;
        return false;
    }

    /// <summary>Draws a box or sphere collider as a translucent fill plus wireframe.</summary>
    public static void DrawGizmo(Collider volume, Color color)
    {
        if (volume == null) return;
        Color fill = new Color(color.r, color.g, color.b, 0.15f);

        if (volume is BoxCollider box)
        {
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.color = fill;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = color;
            Gizmos.DrawWireCube(box.center, box.size);
        }
        else if (volume is SphereCollider sphere)
        {
            Transform t = sphere.transform;
            Vector3 s = t.lossyScale;
            float radius = sphere.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            Vector3 center = t.TransformPoint(sphere.center);
            Gizmos.color = fill;
            Gizmos.DrawSphere(center, radius);
            Gizmos.color = color;
            Gizmos.DrawWireSphere(center, radius);
        }
        else
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(volume.bounds.center, volume.bounds.size);
        }
        Gizmos.matrix = Matrix4x4.identity;
    }
}
