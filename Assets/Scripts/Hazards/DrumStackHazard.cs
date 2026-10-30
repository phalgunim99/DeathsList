using UnityEngine;

/// <summary>
/// A badly stacked pyramid of oil drums. Brushing past it (stage one) gets a clank and a
/// wobble from the top drum, which keeps rocking now and then. Seconds later it arms (the
/// whole top tier teeters with escalating clanks) and collapses, spilling drums across the
/// street. Its lethal zone is where they spill.
/// </summary>
public class DrumStackHazard : CascadeHazard
{
    [Header("Drums")]
    [SerializeField] private Rigidbody[] drums;
    [Tooltip("Drums that wobble when disturbed and teeter when armed (usually the top tier).")]
    [SerializeField] private Transform[] wobblers;
    [Tooltip("Spill direction in this object's local space (away from the wall).")]
    [SerializeField] private Vector3 spillDirection = Vector3.forward;
    [SerializeField] private float spillSpeed = 4f;
    [SerializeField] private float spillSpread = 0.7f;

    [Header("Reactions")]
    [SerializeField] private float disturbedWobble = 4f;
    [SerializeField] private float armedWobble = 10f;
    [SerializeField] private AudioSource clank;
    [SerializeField] private AudioClip disturbClip;
    [SerializeField] private AudioClip collapseClip;
    [Tooltip("Seconds between the little after-clanks while disturbed.")]
    [SerializeField] private float rattleInterval = 1.8f;

    private Vector3[] restPositions;
    private Quaternion[] restRotations;
    private Quaternion[] wobbleRest;
    private float sinceNudge;

    protected override void Awake()
    {
        restPositions = new Vector3[drums.Length];
        restRotations = new Quaternion[drums.Length];
        for (int i = 0; i < drums.Length; i++)
        {
            restPositions[i] = drums[i].transform.localPosition;
            restRotations[i] = drums[i].transform.localRotation;
        }
        wobbleRest = new Quaternion[wobblers.Length];
        for (int i = 0; i < wobblers.Length; i++) wobbleRest[i] = wobblers[i].localRotation;
        base.Awake();
    }

    protected override void OnCascadeReset()
    {
        for (int i = 0; i < drums.Length; i++)
        {
            var rb = drums[i];
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            rb.isKinematic = true;
            rb.transform.SetLocalPositionAndRotation(restPositions[i], restRotations[i]);
        }
    }

    // Stage one: a clank and a single wobble.
    protected override void OnDisturbed()
    {
        sinceNudge = 0f;
        if (clank != null && disturbClip != null) clank.PlayOneShot(disturbClip, 0.8f);
    }

    // Waiting: a decaying wobble after each nudge, and another little clank now and then.
    protected override void WhileDisturbed(float progress)
    {
        sinceNudge += Time.deltaTime;
        if (sinceNudge > rattleInterval)
        {
            sinceNudge = 0f;
            if (clank != null && disturbClip != null) clank.PlayOneShot(disturbClip, 0.35f + 0.4f * progress);
        }
        float a = Mathf.Sin(Time.time * 11f) * disturbedWobble * Mathf.Exp(-sinceNudge * 2.5f);
        Wobble(a);
    }

    protected override void OnSettled() => Wobble(0f);

    // Stage two's cue: the top tier teeters harder and harder.
    protected override void WhileArmed(float progress)
    {
        Wobble(Mathf.Sin(Time.time * 7f) * Mathf.Lerp(disturbedWobble, armedWobble, progress));
    }

    protected override void OnCollapse()
    {
        Vector3 dir = transform.TransformDirection(spillDirection).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        foreach (var rb in drums)
        {
            rb.isKinematic = false;
            Vector3 v = dir * spillSpeed * Random.Range(0.7f, 1.2f) + side * Random.Range(-spillSpread, spillSpread) * spillSpeed;
            rb.AddForce(v, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 4f, ForceMode.VelocityChange);
        }
        if (collapseClip != null) AudioSource.PlayClipAtPoint(collapseClip, transform.position + Vector3.up, 1f);
    }

    private void Wobble(float degrees)
    {
        for (int i = 0; i < wobblers.Length; i++)
            wobblers[i].localRotation = wobbleRest[i] * Quaternion.Euler(degrees, 0f, degrees * 0.4f);
    }
}
