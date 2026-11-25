using System.Collections;
using UnityEngine;

/// <summary>
/// A siren a long way off, passing about once every <see cref="interval"/> seconds: it rises out of the rain, crosses
/// from one side to the other with its pitch falling as it goes by, and fades again. Muffled by a low-pass filter so
/// it is streets away rather than in the room. Uses the chase's two-tone siren loop.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class DistantSiren : MonoBehaviour
{
    [SerializeField] private float interval = 40f;
    [SerializeField] private float jitter = 5f;
    [SerializeField] private float firstPassAfter = 9f;
    [SerializeField] private float passSeconds = 14f;
    [SerializeField] private float peakVolume = 0.13f;
    [Tooltip("Pitch on approach and after passing (the Doppler drop).")]
    [SerializeField] private float pitchApproach = 1.025f, pitchAway = 0.965f;
    [SerializeField] private float cutoff = 850f;

    private AudioSource source;
    private AudioLowPassFilter filter;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
        filter = GetComponent<AudioLowPassFilter>();
        if (filter == null) filter = gameObject.AddComponent<AudioLowPassFilter>();
        filter.cutoffFrequency = cutoff;
    }

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(firstPassAfter);
        while (true)
        {
            yield return Pass(Random.value < 0.5f ? -1f : 1f);
            yield return new WaitForSecondsRealtime(Mathf.Max(5f, interval - passSeconds + Random.Range(-jitter, jitter)));
        }
    }

    private IEnumerator Pass(float fromSide)
    {
        source.time = Random.Range(0f, source.clip != null ? source.clip.length : 0f);
        source.Play();
        for (float t = 0f; t < passSeconds; t += Time.unscaledDeltaTime)
        {
            float k = t / passSeconds;
            float swell = Mathf.Sin(k * Mathf.PI);
            source.volume = peakVolume * swell * swell;
            source.panStereo = Mathf.Lerp(fromSide, -fromSide, k) * 0.6f;
            source.pitch = Mathf.Lerp(pitchApproach, pitchAway, Mathf.SmoothStep(0.35f, 0.65f, k));
            filter.cutoffFrequency = cutoff * Mathf.Lerp(0.75f, 1.15f, swell);
            yield return null;
        }
        source.volume = 0f;
        source.Stop();
    }
}
