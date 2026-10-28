using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// On death: freezes the game, plays the last few seconds back in slow motion from a
/// pulled-back Cinemachine camera that frames the player and the hazard that killed
/// them, and pulses that hazard's static tell. Any key skips. Then hands control back.
/// </summary>
public class DeathReplay : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ReplayRecorder recorder;
    [Tooltip("Our gameplay camera; disabled while the replay camera is live.")]
    [SerializeField] private PlayerCamera playerCamera;
    [Tooltip("Kept inactive until a replay starts.")]
    [SerializeField] private CinemachineCamera replayCamera;
    [SerializeField] private CinemachineFollow replayFollow;
    [Tooltip("Needs three targets: player, hazard, tell.")]
    [SerializeField] private CinemachineTargetGroup targetGroup;

    [Header("Playback")]
    [Tooltip("How much of the recording to show, ending at the moment of death. The recorder keeps more than this.")]
    [SerializeField] private float replaySeconds = 2.5f;
    [SerializeField] private float playbackSpeed = 0.5f;
    [Tooltip("Real seconds to hold on the final frame before restarting.")]
    [SerializeField] private float holdSeconds = 0.6f;

    [Header("Framing")]
    [SerializeField] private float cameraDistance = 7f;
    [SerializeField] private float cameraHeight = 2.5f;
    [Tooltip("Swings the camera off the player-hazard line for a three-quarter view.")]
    [SerializeField] private float sideAngle = 35f;
    [SerializeField] private LayerMask cameraCollision = ~0;
    [SerializeField] private float wallPadding = 0.5f;

    public event Action<Hazard> Started;
    public event Action Finished;

    public bool IsPlaying { get; private set; }
    public float PlaybackSpeed => playbackSpeed;

    private Animator[] animators;
    private Rigidbody[] bodies;
    private RigidbodyInterpolation[] savedInterpolation;
    private bool[] savedKinematic;
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private Coroutine routine;
    private Action pendingFinished;
    private bool cachedComponents;

    private void Start()
    {
        if (replayCamera != null) replayCamera.gameObject.SetActive(false);
    }

    /// <summary>Starts the replay. Returns false (and does nothing) if there's nothing to show.</summary>
    public bool Play(PlayerController player, Hazard killer, Action onFinished)
    {
        if (IsPlaying || recorder == null || replayCamera == null || player == null || killer == null)
            return false;
        if (recorder.FrameCount < 2)
            return false;

        CacheComponents();
        pendingFinished = onFinished;
        routine = StartCoroutine(Run(player, killer));
        return true;
    }

    /// <summary>Ends a replay early without waiting for input.</summary>
    public void Stop()
    {
        if (!IsPlaying) return;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        End(null);
    }

    private Hazard currentKiller;

    private IEnumerator Run(PlayerController player, Hazard killer)
    {
        IsPlaying = true;
        currentKiller = killer;
        recorder.StopRecording();

        float end = recorder.NewestTime;
        float start = Mathf.Max(recorder.OldestTime, end - replaySeconds);

        Freeze();
        FrameShot(player.transform, killer);
        if (killer.Tell != null) killer.Tell.SetHighlighted(true);
        Started?.Invoke(killer);

        float t = start;
        recorder.Apply(t);

        // Any key skips, checked from the very first frame (including the frame of death).
        bool skipped = Input.anyKeyDown;
        if (!skipped) yield return null;

        while (!skipped && t < end)
        {
            if (Input.anyKeyDown) { skipped = true; break; }

            t = Mathf.Min(end, t + Time.unscaledDeltaTime * playbackSpeed);
            recorder.Apply(t);
            yield return null;
        }

        if (!skipped)
        {
            float hold = 0f;
            while (hold < holdSeconds)
            {
                hold += Time.unscaledDeltaTime;
                if (Input.anyKeyDown) break;
                yield return null;
            }
        }

        routine = null;
        End(pendingFinished);
    }

    private void End(Action callback)
    {
        recorder.Apply(recorder.NewestTime); // leave the world as it was at death
        if (currentKiller != null && currentKiller.Tell != null) currentKiller.Tell.SetHighlighted(false);
        currentKiller = null;

        replayCamera.gameObject.SetActive(false);
        if (playerCamera != null) playerCamera.enabled = true;
        Unfreeze();

        recorder.Clear();
        recorder.StartRecording();
        IsPlaying = false;
        pendingFinished = null;

        Finished?.Invoke();
        callback?.Invoke();
    }

    /// <summary>Points the replay camera at the player, the hazard and its tell, pulled back and clear of walls.</summary>
    private void FrameShot(Transform player, Hazard killer)
    {
        Transform hazardFocus = killer.ReplayFocus != null ? killer.ReplayFocus : killer.transform;
        SetTarget(0, player, 1f, 1f);
        SetTarget(1, hazardFocus, 1f, 1.2f);
        SetTarget(2, killer.Tell != null ? killer.Tell.transform : null, 0.7f, 1f);

        Vector3 focus = (player.position + hazardFocus.position) * 0.5f;
        Vector3 across = player.position - hazardFocus.position;
        across.y = 0f;
        if (across.sqrMagnitude < 0.25f) across = -player.forward; // player right under it: look from behind
        Vector3 direction = Quaternion.Euler(0f, sideAngle, 0f) * across.normalized;

        Vector3 offset = direction * cameraDistance + Vector3.up * cameraHeight;
        float allowed = ClearDistance(focus, offset.normalized, offset.magnitude, player, killer.transform);
        offset = offset.normalized * allowed;

        if (replayFollow != null) replayFollow.FollowOffset = offset;
        replayCamera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        replayCamera.PreviousStateIsValid = false;

        if (playerCamera != null) playerCamera.enabled = false;
        replayCamera.gameObject.SetActive(true);
    }

    private void SetTarget(int index, Transform target, float weight, float radius)
    {
        if (targetGroup == null || index >= targetGroup.Targets.Count) return;
        var entry = targetGroup.Targets[index];
        entry.Object = target;
        entry.Weight = target != null ? weight : 0f;
        entry.Radius = radius;
        targetGroup.Targets[index] = entry;
    }

    private float ClearDistance(Vector3 origin, Vector3 direction, float maxDistance, Transform player, Transform hazard)
    {
        int n = Physics.SphereCastNonAlloc(origin, 0.3f, direction, hits, maxDistance, cameraCollision, QueryTriggerInteraction.Ignore);
        float nearest = maxDistance;
        for (int i = 0; i < n; i++)
        {
            Transform hit = hits[i].collider.transform;
            if (hit.IsChildOf(player) || hit.IsChildOf(hazard) || hits[i].distance <= 0f) continue;
            nearest = Mathf.Min(nearest, hits[i].distance - wallPadding);
        }
        return Mathf.Max(1.5f, nearest);
    }

    // ---- Freezing the live simulation while the replay drives transforms ----

    private float savedTimeScale = 1f;

    private void CacheComponents()
    {
        if (cachedComponents) return;
        cachedComponents = true;

        var animatorList = new System.Collections.Generic.List<Animator>();
        var bodyList = new System.Collections.Generic.List<Rigidbody>();
        foreach (var root in recorder.Roots)
        {
            animatorList.AddRange(root.GetComponentsInChildren<Animator>(true));
            bodyList.AddRange(root.GetComponentsInChildren<Rigidbody>(true));
        }
        animators = animatorList.ToArray();
        bodies = bodyList.ToArray();
        savedInterpolation = new RigidbodyInterpolation[bodies.Length];
        savedKinematic = new bool[bodies.Length];
    }

    private bool[] animatorWasEnabled;

    private void Freeze()
    {
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        if (animatorWasEnabled == null || animatorWasEnabled.Length != animators.Length)
            animatorWasEnabled = new bool[animators.Length];
        for (int i = 0; i < animators.Length; i++)
        {
            animatorWasEnabled[i] = animators[i].enabled;
            animators[i].enabled = false; // otherwise it re-poses the rig every frame
        }
        for (int i = 0; i < bodies.Length; i++)
        {
            savedInterpolation[i] = bodies[i].interpolation;
            savedKinematic[i] = bodies[i].isKinematic;
            bodies[i].interpolation = RigidbodyInterpolation.None; // otherwise it overwrites the replayed pose
            bodies[i].isKinematic = true;
        }
    }

    private void Unfreeze()
    {
        for (int i = 0; i < animators.Length; i++)
            animators[i].enabled = animatorWasEnabled[i];
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].isKinematic = savedKinematic[i];
            bodies[i].interpolation = savedInterpolation[i];
        }
        Time.timeScale = savedTimeScale;
    }
}
