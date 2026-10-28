using UnityEngine;

/// <summary>
/// Marks a hazard's static tell (e.g. a rust streak) and can make it pulse with an
/// emissive glow, used by the death replay to show the player what they missed.
/// Highlight materials are made once on Awake, so turning it on allocates nothing.
/// </summary>
public class TellHighlight : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Tooltip("Renderers that make up the tell. Defaults to all renderers under this object.")]
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Color glowColor = new Color(1f, 0.45f, 0.1f);
    [SerializeField] private float minIntensity = 0.4f;
    [SerializeField] private float maxIntensity = 3f;
    [Tooltip("Pulses per second, in real time (unaffected by slow motion).")]
    [SerializeField] private float pulsesPerSecond = 1.5f;

    private Material[] originalMaterials;
    private Material[] glowMaterials;

    public bool IsHighlighted { get; private set; }

    private void Awake()
    {
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>(true);

        originalMaterials = new Material[renderers.Length];
        glowMaterials = new Material[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalMaterials[i] = renderers[i].sharedMaterial;
            var glow = new Material(originalMaterials[i]) { name = originalMaterials[i].name + " (Tell Glow)" };
            glow.EnableKeyword("_EMISSION");
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            glowMaterials[i] = glow;
        }
    }

    public void SetHighlighted(bool on)
    {
        if (on == IsHighlighted) return;
        IsHighlighted = on;
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].sharedMaterial = on ? glowMaterials[i] : originalMaterials[i];
        if (on) UpdateGlow();
    }

    private void Update()
    {
        if (IsHighlighted) UpdateGlow();
    }

    private void UpdateGlow()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulsesPerSecond * 2f * Mathf.PI);
        Color emission = glowColor * Mathf.Lerp(minIntensity, maxIntensity, pulse);
        for (int i = 0; i < glowMaterials.Length; i++)
            glowMaterials[i].SetColor(EmissionColorId, emission);
    }

    private void OnDestroy()
    {
        if (glowMaterials == null) return;
        foreach (var m in glowMaterials)
            if (m != null) Destroy(m);
    }
}
