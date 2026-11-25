using UnityEngine;

/// <summary>
/// Drives the fog glows at the end of the street from the police strobes: a constant base (the scene's blue never
/// quite leaves the air) plus the strobes' flashes, eased so that through fog a hard flash reads as a pulse.
/// </summary>
public class FogGlowPulse : MonoBehaviour
{
    [SerializeField] private Light[] strobes = new Light[0];
    [SerializeField] private Renderer[] glows = new Renderer[0];
    [Tooltip("Intensity of each glow, matching glows.")]
    [SerializeField] private float[] glowIntensity = new float[0];
    [Range(0f, 1f)] [SerializeField] private float baseLevel = 0.45f;
    [SerializeField] private float attack = 18f;
    [SerializeField] private float release = 5f;

    private static readonly int Intensity = Shader.PropertyToID("_Intensity");
    private float[] on;
    private float level;
    private MaterialPropertyBlock block;

    private void Start()
    {
        // FlashingLights captures the "on" intensities in Awake; read them before the first flash changes them.
        on = new float[strobes.Length];
        for (int i = 0; i < strobes.Length; i++) on[i] = strobes[i] != null ? Mathf.Max(strobes[i].intensity, 0.001f) : 1f;
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        float flash = 0f;
        for (int i = 0; i < strobes.Length; i++)
            if (strobes[i] != null) flash += strobes[i].intensity / on[i];
        flash = strobes.Length > 0 ? Mathf.Clamp01(flash / Mathf.Max(1f, strobes.Length * 0.34f)) : 0f;
        float rate = flash > level ? attack : release;
        level = Mathf.Lerp(level, flash, 1f - Mathf.Exp(-rate * Time.unscaledDeltaTime));
        float k = Mathf.Lerp(baseLevel, 1f, level);
        for (int i = 0; i < glows.Length; i++)
        {
            if (glows[i] == null) continue;
            glows[i].GetPropertyBlock(block);
            block.SetFloat(Intensity, (i < glowIntensity.Length ? glowIntensity[i] : 1f) * k);
            glows[i].SetPropertyBlock(block);
        }
    }
}
