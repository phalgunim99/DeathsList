using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Lights that switch on when the player enters a box: a motion-sensor floodlight (goes off again
/// <see cref="holdSeconds"/> after the player leaves) or an upstairs window someone switches on after a
/// delay (stays on: holdSeconds 0). Containment is tested each frame against the box, like EscapeObjectives,
/// so teleports and scripted vaults can't skip it.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class TriggeredLights : MonoBehaviour
{
    [SerializeField] private Light[] lights = new Light[0];
    [SerializeField] private Renderer[] glows = new Renderer[0];
    [SerializeField] private float delayMin = 0f, delayMax = 0f;
    [Tooltip("0 keeps the lights on once triggered. Otherwise they go off this long after the player leaves.")]
    [SerializeField] private float holdSeconds;
    [Tooltip("Switching on draws attention: a noise of this radius at the player (0 for none). The security light, not the windows.")]
    [SerializeField] private float attentionRadius;

    /// <summary>Raised each time these lights switch on.</summary>
    public static event Action<TriggeredLights> SwitchedOn;

    private BoxCollider box;
    private Transform player;
    private float[] on;
    private float switchOnAt = -1f, offAt = -1f;
    private bool lit, triggered;

    public bool Lit => lit;
    public bool IsSecurityLight => holdSeconds > 0f;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        on = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++) on[i] = lights[i] != null ? lights[i].intensity : 0f;
        Set(false);
    }

    private void Update()
    {
        if (player == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            player = pc.transform;
        }
        bool inside = box.bounds.Contains(player.position + Vector3.up * 0.9f);
        if (inside)
        {
            offAt = -1f;
            if (!lit && switchOnAt < 0f && (!triggered || holdSeconds > 0f))
                switchOnAt = Time.time + Random.Range(delayMin, Mathf.Max(delayMin, delayMax));
        }
        else if (lit && holdSeconds > 0f && offAt < 0f) offAt = Time.time + holdSeconds;

        if (switchOnAt >= 0f && Time.time >= switchOnAt)
        {
            switchOnAt = -1f;
            triggered = true;
            Set(true);
            if (attentionRadius > 0f) NoiseSystem.Emit(player.position, attentionRadius, gameObject);
            SwitchedOn?.Invoke(this);
        }
        if (offAt >= 0f && Time.time >= offAt) { offAt = -1f; Set(false); }
    }

    private void Set(bool value)
    {
        lit = value;
        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null) { lights[i].intensity = value ? on[i] : 0f; lights[i].enabled = value; }
        foreach (var g in glows) if (g != null) g.enabled = value;
    }
}
