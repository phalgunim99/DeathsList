using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// The title shot's dolly: pushes the camera along its track over <see cref="pushSeconds"/>, eases back over the
/// same time, and loops. A cosine, so it never starts or stops abruptly. Almost imperceptible by design.
/// </summary>
public class TitleDolly : MonoBehaviour
{
    [SerializeField] private CinemachineSplineDolly dolly;
    [Tooltip("Metres of track travelled (the track's length).")]
    [SerializeField] private float travel = 2f;
    [SerializeField] private float pushSeconds = 45f;

    private float start;

    private void OnEnable() => start = Time.unscaledTime;

    private void Update()
    {
        if (dolly == null) return;
        float t = (Time.unscaledTime - start) / (pushSeconds * 2f);
        dolly.CameraPosition = travel * 0.5f * (1f - Mathf.Cos(t * Mathf.PI * 2f));
    }
}
