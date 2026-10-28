using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Records the local position and rotation of every transform under a set of roots
/// (the player's whole rig and every hazard) each FixedUpdate, into a fixed-size
/// ring buffer. All memory is allocated on Awake, so recording and replaying a
/// death allocates nothing.
/// </summary>
public class ReplayRecorder : MonoBehaviour
{
    [Tooltip("Seconds of history to keep. Longer than the replay window so the window can be tuned up without a code change.")]
    [SerializeField] private float bufferSeconds = 4.5f;
    [Tooltip("Record the player and every Hazard in the scene, found on Awake.")]
    [SerializeField] private bool autoFindPlayerAndHazards = true;
    [Tooltip("Any other hierarchies to record.")]
    [SerializeField] private Transform[] extraRoots;

    private Transform[] roots;
    private Transform[] tracked;
    private PlayerController player;
    private Vector3[] positions;   // [frame * trackedCount + track]
    private Quaternion[] rotations;
    private Vector3[] scales;      // so effects that grow (e.g. a fireball) replay correctly
    private float[] frameTimes;
    private int capacity;
    private int newest = -1;
    private int count;

    public bool IsRecording { get; private set; } = true;
    public int FrameCount => count;
    public IReadOnlyList<Transform> Roots => roots;
    public float OldestTime => count == 0 ? 0f : frameTimes[FrameIndex(0)];
    public float NewestTime => count == 0 ? 0f : frameTimes[newest];

    private void Awake()
    {
        var rootList = new List<Transform>();
        player = FindFirstObjectByType<PlayerController>();
        if (autoFindPlayerAndHazards)
        {
            if (player != null) rootList.Add(player.transform);
            foreach (var hazard in FindObjectsByType<Hazard>(FindObjectsSortMode.None))
                rootList.Add(hazard.transform);
        }
        if (extraRoots != null)
            foreach (var r in extraRoots)
                if (r != null && !rootList.Contains(r)) rootList.Add(r);
        roots = rootList.ToArray();

        var trackedList = new List<Transform>();
        foreach (var root in roots)
            trackedList.AddRange(root.GetComponentsInChildren<Transform>(true));
        tracked = trackedList.ToArray();

        capacity = Mathf.CeilToInt(bufferSeconds / Time.fixedDeltaTime) + 1;
        positions = new Vector3[capacity * tracked.Length];
        rotations = new Quaternion[capacity * tracked.Length];
        scales = new Vector3[capacity * tracked.Length];
        frameTimes = new float[capacity];
    }

    // A respawn teleports the player, so history from before it would replay as a jump.
    private void OnEnable()
    {
        if (player != null) player.Revived += Clear;
    }

    private void OnDisable()
    {
        if (player != null) player.Revived -= Clear;
    }

    private void FixedUpdate()
    {
        if (!IsRecording) return;

        newest = (newest + 1) % capacity;
        int baseIndex = newest * tracked.Length;
        for (int i = 0; i < tracked.Length; i++)
        {
            Transform t = tracked[i];
            positions[baseIndex + i] = t.localPosition;
            rotations[baseIndex + i] = t.localRotation;
            scales[baseIndex + i] = t.localScale;
        }
        frameTimes[newest] = Time.fixedTime;
        if (count < capacity) count++;
    }

    public void StopRecording() => IsRecording = false;
    public void StartRecording() => IsRecording = true;

    /// <summary>Forgets all history, e.g. after a respawn teleport.</summary>
    public void Clear()
    {
        newest = -1;
        count = 0;
    }

    /// <summary>Poses every recorded transform as it was at <paramref name="time"/>, interpolating between frames.</summary>
    public void Apply(float time)
    {
        if (count == 0) return;

        // Find the pair of frames that brackets the requested time.
        int a = 0;
        while (a < count - 2 && frameTimes[FrameIndex(a + 1)] <= time) a++;
        int fa = FrameIndex(a);
        int fb = FrameIndex(Mathf.Min(a + 1, count - 1));
        float ta = frameTimes[fa];
        float tb = frameTimes[fb];
        float blend = tb > ta ? Mathf.Clamp01((time - ta) / (tb - ta)) : 0f;

        int baseA = fa * tracked.Length;
        int baseB = fb * tracked.Length;
        for (int i = 0; i < tracked.Length; i++)
        {
            Transform t = tracked[i];
            if (t == null) continue;
            t.SetLocalPositionAndRotation(
                Vector3.LerpUnclamped(positions[baseA + i], positions[baseB + i], blend),
                Quaternion.SlerpUnclamped(rotations[baseA + i], rotations[baseB + i], blend));
            t.localScale = Vector3.LerpUnclamped(scales[baseA + i], scales[baseB + i], blend);
        }
    }

    /// <summary>Buffer slot of the k-th recorded frame, where 0 is the oldest.</summary>
    private int FrameIndex(int k) => (newest - count + 1 + k + capacity) % capacity;
}
