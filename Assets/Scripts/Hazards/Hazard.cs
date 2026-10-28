using System;
using UnityEngine;

/// <summary>
/// Base class for every hazard. Design rule: nothing may kill the player without
/// visibly showing itself first. The state machine enforces that a hazard is only
/// lethal after it has been Armed (cue playing) for at least MinArmSeconds.
///
/// Dormant  - static tell visible, nothing scheduled
/// Armed    - player tripped the arming volume, cue plays, countdown to firing
/// Firing   - lethal for lethalSeconds
/// Spent    - finished for this leg
/// </summary>
public abstract class Hazard : MonoBehaviour
{
    public enum State { Dormant, Armed, Firing, Spent }

    /// <summary>Shortest warning a hazard may give. Enforced in the Inspector and at runtime.</summary>
    public const float MinArmSeconds = 1.5f;

    [Header("Timing")]
    [Tooltip("Chance this hazard will arm when tripped, rolled once per leg. Below 1 a visible tell is not a promise.")]
    [Range(0f, 1f)]
    [SerializeField] private float armChance = 0.6f;
    [Tooltip("Warning time between the cue and firing. Never below " + "1.5" + " seconds.")]
    [SerializeField] private float armSeconds = 2.2f;
    [Tooltip("How long the hazard stays dangerous after firing.")]
    [SerializeField] private float lethalSeconds = 1.2f;

    [Header("Static tell")]
    [Tooltip("The always-visible sign of this hazard (rust streak, crack, etc). Highlighted in the death replay.")]
    [SerializeField] private TellHighlight tell;

    [Header("Arming cue")]
    [SerializeField] private AudioSource armingAudio;
    [SerializeField] private ParticleSystem armingParticles;

    public event Action<Hazard> Armed;
    public event Action<Hazard> Fired;
    public event Action<Hazard> Spent;

    public abstract HazardArchetype Archetype { get; }

    public TellHighlight Tell => tell;

    /// <summary>What the death replay camera frames. Override to point at the moving part.</summary>
    public virtual Transform ReplayFocus => transform;

    public State CurrentState { get; private set; } = State.Dormant;
    /// <summary>Result of this leg's arm roll. If false, tripping the volume does nothing.</summary>
    public bool WillArmThisLeg { get; private set; }
    public bool IsLethal => CurrentState == State.Firing;

    public float ArmChance => armChance;
    public float ArmSeconds => Mathf.Max(MinArmSeconds, armSeconds);
    public float LethalSeconds => lethalSeconds;

    private float stateTimer;

    protected virtual void Awake()
    {
        ResetForLeg();
    }

    /// <summary>Returns to Dormant and re-rolls whether this hazard will arm this leg.</summary>
    public void ResetForLeg()
    {
        CurrentState = State.Dormant;
        stateTimer = 0f;
        WillArmThisLeg = UnityEngine.Random.value < armChance;
        StopCue(clear: true);
        OnResetForLeg();
    }

    /// <summary>
    /// Starts the warning countdown. Does nothing unless the hazard is Dormant and
    /// won this leg's arm roll. Returns true if it armed.
    /// </summary>
    public bool Arm()
    {
        if (CurrentState != State.Dormant || !WillArmThisLeg)
            return false;

        CurrentState = State.Armed;
        stateTimer = ArmSeconds;
        PlayCue();
        OnArmed();
        Armed?.Invoke(this);
        return true;
    }

    [ContextMenu("Debug: Force Arm (ignores roll)")]
    private void DebugForceArm()
    {
        if (CurrentState != State.Dormant) return;
        WillArmThisLeg = true;
        Arm();
    }

    protected virtual void Update()
    {
        switch (CurrentState)
        {
            case State.Dormant:
                WhileDormant();
                break;

            case State.Armed:
                stateTimer -= Time.deltaTime;
                WhileArmed(1f - Mathf.Clamp01(stateTimer / ArmSeconds));
                if (stateTimer <= 0f) Fire();
                break;

            case State.Firing:
                stateTimer -= Time.deltaTime;
                WhileFiring(1f - Mathf.Clamp01(stateTimer / lethalSeconds));
                if (stateTimer <= 0f) EnterSpent();
                break;
        }
    }

    /// <summary>Ends the lethal window now, e.g. a vehicle that has come to rest.</summary>
    protected void EndFiringEarly()
    {
        if (CurrentState == State.Firing) EnterSpent();
    }

    // Private on purpose: the only way to Firing is through Armed, so the cue always plays first.
    private void Fire()
    {
        CurrentState = State.Firing;
        stateTimer = lethalSeconds;
        StopCue(clear: false);
        OnFired();
        Fired?.Invoke(this);
    }

    private void EnterSpent()
    {
        CurrentState = State.Spent;
        OnSpent();
        Spent?.Invoke(this);
    }

    private void PlayCue()
    {
        if (armingAudio != null) armingAudio.Play();
        if (armingParticles != null) armingParticles.Play(true);
    }

    private void StopCue(bool clear)
    {
        if (armingAudio != null) armingAudio.Stop();
        if (armingParticles != null)
            armingParticles.Stop(true, clear
                ? ParticleSystemStopBehavior.StopEmittingAndClear
                : ParticleSystemStopBehavior.StopEmitting);
    }

    // ---- Hooks for concrete hazards ----

    /// <summary>Restore the dormant look and position.</summary>
    protected virtual void OnResetForLeg() { }
    /// <summary>Called every frame while Dormant, for animated static tells (e.g. a slight roll).</summary>
    protected virtual void WhileDormant() { }
    /// <summary>The cue just started.</summary>
    protected virtual void OnArmed() { }
    /// <summary>Called every frame while Armed. progress goes 0 to 1 as firing approaches.</summary>
    protected virtual void WhileArmed(float progress) { }
    /// <summary>The hazard becomes lethal now.</summary>
    protected abstract void OnFired();
    /// <summary>Called every frame while Firing. progress goes 0 to 1 across the lethal window.</summary>
    protected virtual void WhileFiring(float progress) { }
    /// <summary>The lethal window has ended.</summary>
    protected virtual void OnSpent() { }

    protected virtual void OnValidate()
    {
        if (armSeconds < MinArmSeconds)
        {
            Debug.LogWarning($"{name}: armSeconds can't be below {MinArmSeconds}s, the player needs a warning. Clamped.", this);
            armSeconds = MinArmSeconds;
        }
        lethalSeconds = Mathf.Max(0.1f, lethalSeconds);
    }
}
