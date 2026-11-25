using UnityEngine;

/// <summary>
/// The dog in garden four. Once the player comes near it starts barking and doesn't stop for the rest of the
/// chase. While he is close it is also a noise the hunters can hear (through NoiseSystem, like any other).
/// Its source registers with ChaseAudio to drop out when he is hidden with a hunter close.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class DogBark : MonoBehaviour
{
    [SerializeField] private float startRadius = 11f;
    [SerializeField] private float noiseWhileWithin = 9f;
    [SerializeField] private float noiseRadius = 24f;
    [SerializeField] private float noiseInterval = 2.2f;

    public bool Barking { get; private set; }

    private AudioSource source;
    private Transform player;
    private float nextNoise;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
    }

    private void OnEnable() => ChaseAudio.Duckable.Add(source);
    private void OnDisable() => ChaseAudio.Duckable.Remove(source);

    private void Update()
    {
        if (player == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            player = pc.transform;
        }
        float d = Vector3.Distance(player.position, transform.position);
        if (!Barking && d < startRadius)
        {
            Barking = true;
            source.Play();
        }
        if (Barking && d < noiseWhileWithin && Time.time >= nextNoise)
        {
            nextNoise = Time.time + noiseInterval;
            NoiseSystem.Emit(player.position, noiseRadius, gameObject);
        }
    }
}
