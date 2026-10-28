using UnityEngine;

/// <summary>
/// Animates a static tell so it reads as unstable: a hook swinging, a load slowly turning,
/// a vent cover rattling, a tarp swaying. Purely visual, works on any transform, and holds
/// still once the linked hazard has fired (if one is set).
/// </summary>
public class TellMotion : MonoBehaviour
{
    public enum Mode { Swing, Turn, Rattle }

    [SerializeField] private Mode mode = Mode.Swing;
    [Tooltip("Local axis to swing or turn around.")]
    [SerializeField] private Vector3 axis = Vector3.right;
    [Tooltip("Swing/turn amplitude in degrees.")]
    [SerializeField] private float amplitude = 8f;
    [SerializeField] private float period = 3f;
    [Tooltip("Rattle: max offset in metres and tilt in degrees.")]
    [SerializeField] private float rattleDistance = 0.01f;
    [SerializeField] private float rattleAngle = 2f;
    [Tooltip("Rattle: how many little knocks per second.")]
    [SerializeField] private float rattleRate = 6f;
    [Tooltip("Optional. Stop moving once this hazard fires; resume when it's reset.")]
    [SerializeField] private Hazard hazard;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private float phase;

    private void Awake()
    {
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
        phase = Random.value * 10f;
    }

    private void Update()
    {
        if (hazard != null && (hazard.CurrentState == Hazard.State.Firing || hazard.CurrentState == Hazard.State.Spent))
            return;

        float t = Time.time + phase;
        switch (mode)
        {
            case Mode.Swing:
            {
                float a = Mathf.Sin(t * 2f * Mathf.PI / period) * amplitude;
                transform.localRotation = restRotation * Quaternion.AngleAxis(a, axis);
                break;
            }
            case Mode.Turn:
            {
                // Two slow, out-of-step sines so the turning never looks mechanical.
                float a = (Mathf.Sin(t * 2f * Mathf.PI / period) + 0.4f * Mathf.Sin(t * 2f * Mathf.PI / (period * 0.37f))) * amplitude / 1.4f;
                transform.localRotation = restRotation * Quaternion.AngleAxis(a, axis);
                break;
            }
            case Mode.Rattle:
            {
                // Short knocks that decay between beats.
                float beat = Mathf.Repeat(t * rattleRate, 1f);
                float knock = Mathf.Exp(-beat * 8f);
                float n1 = Mathf.PerlinNoise(t * 23f, 0.3f) * 2f - 1f;
                float n2 = Mathf.PerlinNoise(0.7f, t * 19f) * 2f - 1f;
                transform.localPosition = restPosition + new Vector3(n1, Mathf.Abs(n2), n2) * rattleDistance * knock;
                transform.localRotation = restRotation * Quaternion.Euler(n2 * rattleAngle * knock, 0f, n1 * rattleAngle * knock);
                break;
            }
        }
    }
}
