using UnityEngine;

/// <summary>A failing fluorescent: mostly on, with irregular stutters and the odd long dropout.</summary>
public class FlickerLight : MonoBehaviour
{
    [SerializeField] private Light[] lights = new Light[0];
    [SerializeField] private Renderer[] glows = new Renderer[0];
    [SerializeField] private float minOn = 0.4f, maxOn = 3.5f;

    private float[] on;
    private float nextChange;
    private int burst;
    private bool lit = true;

    private void Awake()
    {
        on = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++) on[i] = lights[i] != null ? lights[i].intensity : 0f;
    }

    private void Update()
    {
        if (Time.time < nextChange) return;
        if (burst > 0)
        {
            burst--;
            Set(!lit);
            nextChange = Time.time + Random.Range(0.03f, 0.12f);
            return;
        }
        if (!lit) { Set(true); nextChange = Time.time + Random.Range(minOn, maxOn); return; }
        // Stutter, or occasionally go dark for a moment.
        if (Random.value < 0.2f) { Set(false); nextChange = Time.time + Random.Range(0.4f, 1.2f); }
        else { burst = Random.Range(2, 7); Set(false); nextChange = Time.time + Random.Range(0.03f, 0.1f); }
    }

    private void Set(bool value)
    {
        lit = value;
        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null) lights[i].intensity = value ? on[i] : on[i] * 0.04f;
        foreach (var g in glows) if (g != null) g.enabled = value;
    }
}

