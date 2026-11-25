using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Motion blur that rises with the player's speed: none at a walk, <see cref="maxIntensity"/> at a full sprint.
/// Works on the volume's runtime copy of its profile, so the asset on disk is never changed by playing.
/// </summary>
public class SpeedMotionBlur : MonoBehaviour
{
    [SerializeField] private Volume volume;
    [SerializeField] private PlayerController player;
    [SerializeField] private float minIntensity = 0f;
    [SerializeField] private float maxIntensity = 0.55f;
    [SerializeField] private float response = 4f;

    private MotionBlur blur;
    private float current;

    private void Start()
    {
        if (volume == null) volume = GetComponent<Volume>();
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (volume != null && volume.profile.TryGet(out blur)) blur.intensity.overrideState = true;
    }

    private void Update()
    {
        if (blur == null || player == null) return;
        float k = Mathf.InverseLerp(player.WalkSpeed, player.SprintSpeed, player.PlanarSpeed);
        current = Mathf.MoveTowards(current, Mathf.Lerp(minIntensity, maxIntensity, k), response * Time.deltaTime);
        blur.intensity.value = current;
    }
}
