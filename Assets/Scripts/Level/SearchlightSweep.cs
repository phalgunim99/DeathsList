using UnityEngine;

/// <summary>Slowly sweeps a guard tower searchlight left and right around its starting aim.</summary>
public class SearchlightSweep : MonoBehaviour
{
    [Tooltip("Total sweep arc in degrees.")]
    public float sweepDegrees = 70f;
    [Tooltip("Seconds for one full left-right-left cycle.")]
    public float period = 22f;
    [Range(0f, 1f)] public float phase;

    Quaternion centre;

    void Awake() => centre = transform.localRotation;

    void Update()
    {
        float t = Mathf.Sin((Time.time / period + phase) * Mathf.PI * 2f);
        transform.localRotation = Quaternion.AngleAxis(t * sweepDegrees * 0.5f, Vector3.up) * centre;
    }
}
