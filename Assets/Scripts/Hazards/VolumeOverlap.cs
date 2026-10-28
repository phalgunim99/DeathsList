using UnityEngine;

/// <summary>
/// Checks whether a collider is inside a trigger BoxCollider right now.
/// Used instead of OnTriggerStay so the answer is exact at the moment it's asked
/// and doesn't go stale when the player is teleported on respawn.
/// </summary>
public static class VolumeOverlap
{
    private static readonly Collider[] Buffer = new Collider[32];

    public static bool Contains(BoxCollider box, Collider target)
    {
        if (box == null || target == null || !box.enabled || !target.enabled)
            return false;

        Transform t = box.transform;
        Vector3 center = t.TransformPoint(box.center);
        Vector3 scale = t.lossyScale;
        Vector3 halfExtents = new Vector3(
            Mathf.Abs(box.size.x * scale.x),
            Mathf.Abs(box.size.y * scale.y),
            Mathf.Abs(box.size.z * scale.z)) * 0.5f;

        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, Buffer, t.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
            if (Buffer[i] == target) return true;
        return false;
    }

    /// <summary>Draws a box collider as a translucent fill plus wireframe.</summary>
    public static void DrawGizmo(BoxCollider box, Color color)
    {
        if (box == null) return;
        Gizmos.matrix = box.transform.localToWorldMatrix;
        Gizmos.color = new Color(color.r, color.g, color.b, 0.15f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = color;
        Gizmos.DrawWireCube(box.center, box.size);
        Gizmos.matrix = Matrix4x4.identity;
    }
}
