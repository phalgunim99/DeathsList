using UnityEngine;
using UnityEngine.UI;

/// <summary>Temporary debug readout for RunClock. Remove once real UI exists.</summary>
public class RunClockLabel : MonoBehaviour
{
    [SerializeField] private RunClock clock;
    [SerializeField] private Text label;
    [Tooltip("Optional. Shows the leg number and death/complete states.")]
    [SerializeField] private GameRunner runner;

    private string lastBonus = "";
    private float bonusShownUntil;

    private void OnEnable()
    {
        if (clock == null) return;
        clock.BonusAwarded += OnBonus;
        clock.Expired += OnExpired;
    }

    private void OnDisable()
    {
        if (clock == null) return;
        clock.BonusAwarded -= OnBonus;
        clock.Expired -= OnExpired;
    }

    private void OnBonus(float seconds, string reason)
    {
        lastBonus = $"+{seconds:0}s {reason}";
        bonusShownUntil = Time.time + 1.5f;
    }

    private void OnExpired() => lastBonus = "";

    private void Update()
    {
        if (clock == null || label == null) return;

        if (runner != null && runner.Replay != null && runner.Replay.IsPlaying)
        {
            label.text = $"REPLAY  {runner.Replay.PlaybackSpeed:0.##}x\nWatch the glowing tell. Any key to skip";
            label.color = new Color(1f, 0.6f, 0.25f);
            return;
        }
        if (runner != null && runner.State == GameRunner.RunState.Dead)
        {
            label.text = "DEAD\n" + runner.LastDeathCause;
            label.color = Color.red;
            return;
        }
        if (runner != null && runner.State == GameRunner.RunState.Intermission)
        {
            label.text = $"LEG {runner.CurrentLeg + 1} COMPLETE";
            label.color = Color.white;
            return;
        }
        if (runner != null && runner.State == GameRunner.RunState.Complete)
        {
            label.text = "RUN COMPLETE";
            label.color = Color.green;
            return;
        }

        if (clock.HasExpired)
        {
            label.text = "TIME UP";
            label.color = Color.red;
            return;
        }

        string text = clock.Remaining.ToString("0.0");
        if (runner != null) text = $"Leg {runner.CurrentLeg + 1}/{runner.LegCount}   " + text;
        if (clock.IsPenalised) text += "  x2 — keep moving!";
        if (Time.time < bonusShownUntil) text += "\n" + lastBonus;

        label.text = text;
        label.color = clock.IsPenalised ? new Color(1f, 0.45f, 0.3f) : Color.white;
    }
}
