using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Owns a run: a sequence of legs, each with less time on the clock.
/// Handles starting legs, player death and restart, and leg completion.
/// </summary>
public class GameRunner : MonoBehaviour
{
    public enum RunState { Idle, Running, Dead, Intermission, Complete }

    [Header("References")]
    [SerializeField] private PlayerController player;
    [SerializeField] private RunClock clock;
    [SerializeField] private Transform spawnPoint;
    [Tooltip("Leave empty to collect every Hazard in the scene on Awake.")]
    [SerializeField] private Hazard[] hazards;
    [Tooltip("Optional. Plays when a hazard kills the player, before the leg restarts.")]
    [SerializeField] private DeathReplay deathReplay;
    [Tooltip("Optional. Runs between legs: an NPC set piece and a title card, then the next leg.")]
    [SerializeField] private LegHandoff legHandoff;

    [Header("Hazard density")]
    [Tooltip("How densely the HazardSpawner fills each route between the hand-placed hazards.")]
    [SerializeField] private HazardDensity hazardDensity = new HazardDensity();

    [Header("Run")]
    [SerializeField] private float[] legSeconds = { 90f, 70f, 50f, 35f };
    [Tooltip("Pause after death before the leg restarts.")]
    [SerializeField] private float restartDelay = 2f;

    public event Action<int> LegStarted;
    public event Action<int> LegCompleted;
    public event Action<string> PlayerKilled;
    public event Action RunCompleted;

    public PlayerController Player => player;
    public Collider PlayerCollider { get; private set; }
    public RunClock Clock => clock;
    public RunState State { get; private set; } = RunState.Idle;
    public bool IsLegRunning => State == RunState.Running;
    public int CurrentLeg { get; private set; }
    public int LegCount => legSeconds.Length;
    public string LastDeathCause { get; private set; } = "";
    public DeathReplay Replay => deathReplay;
    public HazardDensity Density => hazardDensity;

    private Coroutine restartRoutine;

    private void Awake()
    {
        if (player != null) PlayerCollider = player.GetComponent<CharacterController>();
        if (hazards == null || hazards.Length == 0)
            hazards = FindObjectsByType<Hazard>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        if (clock != null) clock.Expired += OnClockExpired;
    }

    private void OnDisable()
    {
        if (clock != null) clock.Expired -= OnClockExpired;
    }

    private void Start()
    {
        StartLeg(0);
    }

    /// <summary>Resets every hazard (re-rolling which will arm), respawns the player and starts the clock.</summary>
    public void StartLeg(int legIndex)
    {
        if (legSeconds.Length == 0)
        {
            Debug.LogError("GameRunner: legSeconds is empty.", this);
            return;
        }

        if (restartRoutine != null)
        {
            StopCoroutine(restartRoutine);
            restartRoutine = null;
        }
        if (deathReplay != null && deathReplay.IsPlaying)
            deathReplay.Stop();

        CurrentLeg = Mathf.Clamp(legIndex, 0, legSeconds.Length - 1);

        foreach (var hazard in hazards)
            if (hazard != null) hazard.ResetForLeg();

        Vector3 position = spawnPoint != null ? spawnPoint.position : player.transform.position;
        player.Revive(position);
        if (spawnPoint != null)
            player.transform.rotation = Quaternion.Euler(0f, spawnPoint.eulerAngles.y, 0f);

        clock.Restart(legSeconds[CurrentLeg]);
        State = RunState.Running;
        LegStarted?.Invoke(CurrentLeg);
    }

    /// <summary>
    /// Kills the player and stops the clock. If a hazard did it, plays the death replay
    /// first; otherwise restarts the current leg after a short pause.
    /// </summary>
    public void KillPlayer(string cause = "", Hazard killer = null)
    {
        if (State != RunState.Running) return;

        State = RunState.Dead;
        LastDeathCause = cause;
        player.Kill();
        clock.Pause();
        PlayerKilled?.Invoke(cause);

        bool replaying = deathReplay != null && killer != null
                         && deathReplay.Play(player, killer, () => StartLeg(CurrentLeg));
        if (!replaying)
            restartRoutine = StartCoroutine(RestartAfterDelay());
    }

    /// <summary>Finishes the current leg and starts the next one, or ends the run after the last.</summary>
    public void CompleteLeg()
    {
        if (State != RunState.Running) return;

        clock.Pause();
        LegCompleted?.Invoke(CurrentLeg);

        if (CurrentLeg + 1 < legSeconds.Length)
        {
            int next = CurrentLeg + 1;
            if (legHandoff != null)
            {
                // The handoff starts the next leg itself, behind its title card.
                State = RunState.Intermission;
                legHandoff.Play(next, legSeconds[CurrentLeg], legSeconds[next]);
            }
            else
            {
                StartLeg(next);
            }
        }
        else
        {
            State = RunState.Complete;
            RunCompleted?.Invoke();
        }
    }

    private IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSeconds(restartDelay);
        restartRoutine = null;
        StartLeg(CurrentLeg);
    }

    private void OnClockExpired()
    {
        KillPlayer("Out of time");
    }
}
