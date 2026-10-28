using System;
using UnityEngine;

/// <summary>
/// Countdown for a run. Drains faster while the player hesitates, and can be
/// topped up with bonus time.
/// </summary>
public class RunClock : MonoBehaviour
{
    public const float CloseCallBonus = 4f;
    public const float SafeSurvivalBonus = 1f;

    [SerializeField] private PlayerController player;
    [SerializeField] private float startingTime = 90f;
    [SerializeField] private bool startOnAwake = true;

    [Header("Hesitation penalty")]
    [Tooltip("Planar speed below this counts as hesitating.")]
    [SerializeField] private float hesitationSpeed = 0.5f;
    [Tooltip("Seconds of hesitation before the faster drain kicks in.")]
    [SerializeField] private float hesitationGrace = 2f;
    [SerializeField] private float hesitationDrainMultiplier = 2f;

    /// <summary>Raised whenever the remaining time changes. Argument: seconds remaining.</summary>
    public event Action<float> TimeChanged;
    /// <summary>Raised when bonus time is added. Arguments: seconds added, reason.</summary>
    public event Action<float, string> BonusAwarded;
    /// <summary>Raised once when the clock reaches zero.</summary>
    public event Action Expired;

    public float Remaining { get; private set; }
    public float StartingTime => startingTime;
    public bool IsRunning { get; private set; }
    public bool HasExpired { get; private set; }
    /// <summary>True while the faster hesitation drain is active.</summary>
    public bool IsPenalised { get; private set; }

    /// <summary>Remaining time as 0-1 of the starting time. Bonus time above the start reads as 1.</summary>
    public float Normalised => startingTime > 0f ? Mathf.Clamp01(Remaining / startingTime) : 0f;

    private float hesitationTimer;

    private void Awake()
    {
        Remaining = startingTime;
        if (startOnAwake) IsRunning = true;
    }

    private void Update()
    {
        if (!IsRunning || HasExpired) return;

        float speed = player != null ? player.PlanarSpeed : 0f;
        if (speed < hesitationSpeed)
            hesitationTimer += Time.deltaTime;
        else
            hesitationTimer = 0f;

        IsPenalised = hesitationTimer > hesitationGrace;
        float rate = IsPenalised ? hesitationDrainMultiplier : 1f;

        SetRemaining(Remaining - Time.deltaTime * rate);
    }

    /// <summary>Sets a new starting time (e.g. for the next leg), resets to it and starts counting down.</summary>
    public void Restart(float newStartingTime)
    {
        startingTime = Mathf.Max(0.01f, newStartingTime);
        Restart();
    }

    /// <summary>Resets to the starting time and starts counting down.</summary>
    public void Restart()
    {
        HasExpired = false;
        hesitationTimer = 0f;
        IsPenalised = false;
        IsRunning = true;
        SetRemaining(startingTime);
    }

    public void Pause() => IsRunning = false;
    public void Resume() { if (!HasExpired) IsRunning = true; }

    /// <summary>Adds <paramref name="seconds"/> to the clock. Ignored after expiry.</summary>
    public void AwardBonus(float seconds, string reason = "Bonus")
    {
        if (HasExpired || seconds <= 0f) return;
        SetRemaining(Remaining + seconds);
        BonusAwarded?.Invoke(seconds, reason);
    }

    public void AwardCloseCall() => AwardBonus(CloseCallBonus, "Close call");
    public void AwardSafeSurvival() => AwardBonus(SafeSurvivalBonus, "Safe survival");

    private void SetRemaining(float value)
    {
        value = Mathf.Max(0f, value);
        if (Mathf.Approximately(value, Remaining) && value > 0f) return;

        Remaining = value;
        TimeChanged?.Invoke(Remaining);

        if (Remaining <= 0f && !HasExpired)
        {
            HasExpired = true;
            IsRunning = false;
            IsPenalised = false;
            Expired?.Invoke();
        }
    }
}
