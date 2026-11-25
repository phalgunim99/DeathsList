using UnityEngine;

/// <summary>
/// Emergency-vehicle strobes: two groups (A and B) of lights and glowing lens meshes that alternate,
/// each firing a double flash per cycle. Light intensities are captured on Awake as the "on" level.
/// </summary>
public class FlashingLights : MonoBehaviour
{
    [SerializeField] private Light[] groupA = new Light[0];
    [SerializeField] private Light[] groupB = new Light[0];
    [SerializeField] private Renderer[] glowA = new Renderer[0];
    [SerializeField] private Renderer[] glowB = new Renderer[0];
    [Tooltip("Seconds for one full A-then-B cycle.")]
    [SerializeField] private float period = 0.9f;
    [SerializeField] private float phase;

    private float[] onA, onB;

    private void Awake()
    {
        onA = Capture(groupA);
        onB = Capture(groupB);
    }

    private static float[] Capture(Light[] ls)
    {
        var v = new float[ls.Length];
        for (int i = 0; i < ls.Length; i++) v[i] = ls[i] != null ? ls[i].intensity : 0f;
        return v;
    }

    private void Update()
    {
        float t = Mathf.Repeat(Time.time / period + phase, 1f);
        Apply(groupA, glowA, onA, Pulse(t));
        Apply(groupB, glowB, onB, Pulse(Mathf.Repeat(t + 0.5f, 1f)));
    }

    /// <summary>Two short flashes in the first half of the cycle.</summary>
    private static float Pulse(float t) => (t < 0.12f || (t > 0.2f && t < 0.32f)) ? 1f : 0f;

    private static void Apply(Light[] ls, Renderer[] glows, float[] on, float k)
    {
        for (int i = 0; i < ls.Length; i++) if (ls[i] != null) ls[i].intensity = on[i] * k;
        foreach (var r in glows) if (r != null) r.enabled = k > 0.5f;
    }
}

