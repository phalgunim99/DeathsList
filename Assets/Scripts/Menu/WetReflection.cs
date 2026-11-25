using UnityEngine;

/// <summary>
/// A light's reflection in the wet road: a soft streak lying on the tarmac where the light's mirror image meets the
/// road for the current camera, drawn out towards the camera as reflections on wet ground are. Re-placed every frame,
/// so it stays true as the title camera dollies. Its quad draws with the FogGlow shader (the light) and
/// WetReflectionDepth (the image's true depth, so depth of field keeps the reflection as sharp as its lamp).
/// </summary>
public class WetReflection : MonoBehaviour
{
    [SerializeField] private Transform source;
    [SerializeField] private float roadHeight = 0.02f;
    [SerializeField] private float width = 0.7f;
    [Tooltip("Streak length as a fraction of its distance from the camera.")]
    [SerializeField] private float stretch = 0.55f;
    [SerializeField] private float minLength = 2f, maxLength = 26f;

    private Camera cam;
    private Renderer rend;
    private MaterialPropertyBlock block;
    private static readonly int SourcePos = Shader.PropertyToID("_SourcePos");

    private void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam != null) Place(cam.transform.position);
    }

    /// <summary>Puts the streak at the mirror point of <see cref="source"/> as seen from <paramref name="eye"/>.</summary>
    public void Place(Vector3 eye)
    {
        if (source == null) return;
        Vector3 h = source.position;
        float above = eye.y - roadHeight, below = h.y - roadHeight;
        if (above <= 0f || below <= 0f) return;
        Vector3 mirrored = new Vector3(h.x, roadHeight - below, h.z);
        Vector3 m = eye + (mirrored - eye) * (above / (above + below));
        m.y = roadHeight;
        Vector3 toEye = eye - m; toEye.y = 0f;
        float d = toEye.magnitude;
        if (d < 0.01f) return;
        transform.SetPositionAndRotation(m, Quaternion.Euler(90f, Quaternion.LookRotation(toEye).eulerAngles.y, 0f));
        transform.localScale = new Vector3(width, Mathf.Clamp(d * stretch, minLength, maxLength), 1f);

        // The depth pass (WetReflectionDepth) needs the light, to put the image as far away as the light really is.
        if (rend == null) rend = GetComponent<Renderer>();
        if (rend == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);
        block.SetVector(SourcePos, h);
        rend.SetPropertyBlock(block);
    }

    public void Set(Transform light, float streakWidth)
    {
        source = light;
        width = streakWidth;
    }
}
