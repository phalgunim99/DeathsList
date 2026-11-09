using UnityEngine;

/// <summary>
/// A designed route between two major areas. Child transforms are the waypoints, in order.
/// Every pair of major areas has at least one fast/exposed and one slow/covered route.
/// </summary>
public class StealthRoute : MonoBehaviour
{
    public enum Exposure { FastExposed, SlowCovered }

    public Exposure exposure;
    public string from;
    public string to;

    void OnDrawGizmos()
    {
        Gizmos.color = exposure == Exposure.FastExposed ? new Color(1f, 0.55f, 0.1f) : new Color(0.2f, 0.85f, 0.4f);
        for (int i = 1; i < transform.childCount; i++)
            Gizmos.DrawLine(transform.GetChild(i - 1).position, transform.GetChild(i).position);
        for (int i = 0; i < transform.childCount; i++)
            Gizmos.DrawSphere(transform.GetChild(i).position, 0.35f);
    }
}
