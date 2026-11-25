using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Keeps the rain emitter centred over the camera. The particles simulate in world space, so the streaks
/// already falling stay put as the camera runs through them.
/// </summary>
public class RainFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float height = 9f;
    [Tooltip("Shift the emitter this many seconds ahead along the camera's velocity, so running doesn't outpace it.")]
    [SerializeField] private float lead = 0.6f;

    private Vector3 lastTarget;

    private void LateUpdate()
    {
        if (target == null) { if (Camera.main == null) return; target = Camera.main.transform; lastTarget = target.position; }
        Vector3 v = Time.deltaTime > 0f ? (target.position - lastTarget) / Time.deltaTime : Vector3.zero;
        lastTarget = target.position;
        v.y = 0f;
        transform.position = target.position + Vector3.up * height + Vector3.ClampMagnitude(v, 10f) * lead;
    }
}

