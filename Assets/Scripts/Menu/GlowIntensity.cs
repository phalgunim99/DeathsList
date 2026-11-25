using UnityEngine;

/// <summary>A fixed brightness for one FogGlow renderer, applied through a property block so glows can share a material.</summary>
public class GlowIntensity : MonoBehaviour
{
    [SerializeField] private float intensity = 1f;

    public void Set(float value) => intensity = value;

    private void OnEnable()
    {
        var r = GetComponent<Renderer>();
        if (r == null) return;
        var block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetFloat("_Intensity", intensity);
        r.SetPropertyBlock(block);
    }
}
