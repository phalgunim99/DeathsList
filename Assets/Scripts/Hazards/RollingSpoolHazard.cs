using UnityEngine;

/// <summary>
/// A heavy cable spool parked on a slope with its wedge kicked out. It rocks gently (the
/// static tell), breaks loose with a loud crack behind the player (the cue), then rolls
/// down the route after them, spinning on its axle, until it smashes at the end point.
/// </summary>
public class RollingSpoolHazard : PursuitHazard
{
    [Header("Spool")]
    [Tooltip("The spinning drum; rolls about its local X axis.")]
    [SerializeField] private Transform drum;
    [SerializeField] private float radius = 1f;
    [SerializeField] private float rockAngle = 2f;
    [SerializeField] private float rockPeriod = 2.6f;
    [SerializeField] private AudioClip crashClip;

    private Quaternion drumRest;

    protected override void Awake()
    {
        drumRest = drum.localRotation;
        base.Awake();
    }

    protected override void OnPursuitReset() => drum.localRotation = drumRest;

    // Static tell: it rocks back and forth against nothing.
    protected override void WhileDormant()
    {
        float a = Mathf.Sin(Time.time * 2f * Mathf.PI / rockPeriod) * rockAngle;
        drum.localRotation = drumRest * Quaternion.Euler(a, 0f, 0f);
    }

    // Straining to go: it rocks harder, leaning forward more and more.
    protected override void WhileArmed(float progress)
    {
        float a = Mathf.Sin(Time.time * 9f) * rockAngle * (1f + 2f * progress) + 6f * progress;
        drum.localRotation = drumRest * Quaternion.Euler(a, 0f, 0f);
    }

    protected override void OnMoved(float distanceThisStep, float currentSpeed)
    {
        drum.Rotate(Vector3.right, distanceThisStep / radius * Mathf.Rad2Deg, Space.Self);
    }

    protected override void OnCrash()
    {
        if (crashClip != null) AudioSource.PlayClipAtPoint(crashClip, Mover.position, 1f);
    }
}
