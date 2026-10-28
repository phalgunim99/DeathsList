using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What happens between legs. The player's input locks and the camera holds on the
/// nearest living NPC while its fate hazard arms and kills it. Then a title card names
/// the next leg and its shorter time, and behind the card the next leg is started
/// (fresh arm rolls, player back at spawn). The clock waits until the card is gone.
/// </summary>
public class LegHandoff : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameRunner runner;
    [SerializeField] private PlayerCamera playerCamera;
    [Tooltip("Kept inactive until a handoff starts.")]
    [SerializeField] private CinemachineCamera handoffCamera;
    [Tooltip("Needs three targets: NPC, hazard, tell.")]
    [SerializeField] private CinemachineTargetGroup targetGroup;

    [Header("Title card")]
    [SerializeField] private CanvasGroup titleCard;
    [SerializeField] private Text titleText;
    [SerializeField] private Text timeText;
    [SerializeField] private Text epitaphText;
    [SerializeField] private float cardFadeSeconds = 0.35f;
    [SerializeField] private float cardHoldSeconds = 1.8f;

    [Header("Set piece")]
    [Tooltip("Hold on the body this long after the NPC dies.")]
    [SerializeField] private float holdAfterDeath = 0.8f;
    [Tooltip("Give up waiting for the death after this long (e.g. a blocked path).")]
    [SerializeField] private float maxSetPieceSeconds = 6f;
    [SerializeField] private float cameraDistance = 7f;
    [SerializeField] private float cameraHeight = 2.5f;
    [Tooltip("Directions tried around the shot. The one with clear views of both NPC and hazard wins.")]
    [SerializeField] private int cameraCandidates = 12;
    [Tooltip("Keep the camera at least this far from a vehicle's path.")]
    [SerializeField] private float sweepClearance = 2.2f;
    [SerializeField] private LayerMask cameraCollision = ~0;
    [SerializeField] private float wallPadding = 0.5f;

    public bool IsPlaying { get; private set; }
    public Npc CurrentNpc { get; private set; }

    private Npc[] npcs;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    private void Awake()
    {
        npcs = FindObjectsByType<Npc>(FindObjectsSortMode.None);
        if (titleCard != null)
        {
            titleCard.alpha = 0f;
            titleCard.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        if (handoffCamera != null) handoffCamera.gameObject.SetActive(false);
    }

    /// <summary>Runs the handoff into <paramref name="nextLeg"/>. GameRunner calls this from CompleteLeg.</summary>
    public void Play(int nextLeg, float previousSeconds, float nextSeconds)
    {
        if (IsPlaying) return;
        StartCoroutine(Run(nextLeg, previousSeconds, nextSeconds));
    }

    private IEnumerator Run(int nextLeg, float previousSeconds, float nextSeconds)
    {
        IsPlaying = true;
        var player = runner.Player;
        player.InputEnabled = false;

        // 1) The set piece on the nearest living NPC that has a fate.
        Npc npc = FindNearestNpc(player.transform.position);
        CurrentNpc = npc;
        if (npc != null)
        {
            Hazard hazard = npc.FateHazard;
            PrepareToArm(hazard);
            FrameShot(npc, hazard);
            hazard.Arm();
            npc.Cue(hazard.ArmSeconds);

            float elapsed = 0f;
            while (!npc.IsDead && elapsed < maxSetPieceSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            for (float t = 0f; t < holdAfterDeath; t += Time.deltaTime) yield return null;
        }

        // 2) Title card in; behind it, start the next leg with the clock held.
        SetCardText(nextLeg, previousSeconds, nextSeconds, npc);
        yield return FadeCard(0f, 1f);

        if (handoffCamera != null) handoffCamera.gameObject.SetActive(false);
        if (playerCamera != null) playerCamera.enabled = true;

        runner.StartLeg(nextLeg);
        runner.Clock.Pause();
        player.InputEnabled = false;

        for (float t = 0f; t < cardHoldSeconds; t += Time.deltaTime) yield return null;
        yield return FadeCard(1f, 0f);

        // 3) Go.
        player.InputEnabled = true;
        runner.Clock.Resume();
        CurrentNpc = null;
        IsPlaying = false;
    }

    private Npc FindNearestNpc(Vector3 from)
    {
        Npc best = null;
        float bestDist = float.MaxValue;
        foreach (var npc in npcs)
        {
            if (npc == null || npc.IsDead || npc.FateHazard == null) continue;
            float d = (npc.transform.position - from).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = npc; }
        }
        return best;
    }

    // Uses the hazard's own public reset/roll until it's set to arm; it may be mid-cycle
    // or spent from the player's run, and Arm() only works from Dormant.
    private static void PrepareToArm(Hazard hazard)
    {
        for (int i = 0; i < 64 && !(hazard.CurrentState == Hazard.State.Dormant && hazard.WillArmThisLeg); i++)
            hazard.ResetForLeg();
    }

    /// <summary>
    /// A locked-off shot: the camera is placed once, around where the death will happen
    /// (the NPC's mark and the hazard), then only turns and zooms to keep everyone in frame
    /// as the NPC walks in. It never moves, so it can't drift through a wall.
    /// </summary>
    private void FrameShot(Npc npc, Hazard hazard)
    {
        Transform focus = hazard.ReplayFocus != null ? hazard.ReplayFocus : hazard.transform;
        SetTarget(0, npc.transform, 1f, 1f);
        SetTarget(1, focus, 1f, 1.2f);
        SetTarget(2, hazard.Tell != null ? hazard.Tell.transform : null, 0.7f, 1f);

        Vector3 mark = npc.DeathMark;
        Vector3 centre = (mark + focus.position) * 0.5f;
        Vector3 camPos = ChooseCameraPosition(centre, mark, npc.transform, focus, hazard.transform);
        Quaternion camRot = Quaternion.LookRotation(centre - camPos);

        // No Follow target: position stays put; LookAt (the group) drives rotation and zoom.
        handoffCamera.Follow = null;
        if (targetGroup != null) targetGroup.DoUpdate();

        if (playerCamera != null) playerCamera.enabled = false;
        handoffCamera.transform.SetPositionAndRotation(camPos, camRot);
        handoffCamera.gameObject.SetActive(true);
        handoffCamera.PreviousStateIsValid = false;
        handoffCamera.ForceCameraPosition(camPos, camRot);
    }

    /// <summary>
    /// Searches camera spots around the death and returns the best one. Candidates fan out
    /// in every direction from two origins (the mark/hazard midpoint and the mark itself),
    /// at two distances and two heights, so tight spaces like alleys still have options.
    /// A spot scores for seeing the mark, the hazard and the NPC's current position, for
    /// distance from the action, for a side-on angle, and for keeping the NPC in front.
    /// </summary>
    private Vector3 ChooseCameraPosition(Vector3 centre, Vector3 mark, Transform npc, Transform focus, Transform hazardRoot)
    {
        Vector3 across = mark - focus.position;
        across.y = 0f;
        Vector3 acrossDir = across.sqrMagnitude > 0.01f ? across.normalized : npc.forward;
        Vector3 markHead = mark + Vector3.up * 1.5f;
        Vector3 npcNowHead = npc.position + Vector3.up * 1.5f;
        Vector3 focusPoint = focus.position + Vector3.up * 0.6f;
        var sweep = hazardRoot.GetComponent<LateralSweepHazard>();

        Vector3[] origins = { centre, mark + Vector3.up * 0.9f };
        float[] distances = { cameraDistance, cameraDistance * 0.6f };
        float[] heights = { cameraHeight, 1.2f };

        Vector3 best = centre + Vector3.back * cameraDistance + Vector3.up * cameraHeight;
        float bestScore = float.MinValue;
        int count = Mathf.Max(4, cameraCandidates);
        foreach (var origin in origins)
        foreach (var distance in distances)
        foreach (var height in heights)
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward;
            Vector3 offset = dir * distance + Vector3.up * height;
            float allowed = ClearDistance(origin, offset.normalized, offset.magnitude, npc, hazardRoot);
            Vector3 camPos = origin + offset.normalized * allowed;
            if (InsideGeometry(camPos, npc, hazardRoot)) continue;
            // Don't stand where a vehicle is about to drive.
            if (sweep != null && DistanceToSweep(camPos, sweep) < sweepClearance) continue;

            bool seesMark = HasLineOfSight(camPos, markHead, npc, hazardRoot);
            bool seesHazard = HasLineOfSight(camPos, focusPoint, npc, hazardRoot);
            bool seesNpcNow = HasLineOfSight(camPos, npcNowHead, npc, hazardRoot);
            float visibility = (seesMark ? 0.4f : 0f) + (seesHazard ? 0.4f : 0f) + (seesNpcNow ? 0.2f : 0f);
            float room = Mathf.Clamp01(Vector3.Distance(camPos, mark) / cameraDistance);
            Vector3 view = camPos - mark; view.y = 0f;
            float sideOn = view.sqrMagnitude > 0.01f ? 1f - 0.5f * Mathf.Abs(Vector3.Dot(view.normalized, acrossDir)) : 0.5f;
            // Keep the NPC in the foreground, so a hazard that moves (a van) comes toward
            // the camera and the hit stays in view instead of being hidden behind it.
            float npcInFront = (camPos - mark).sqrMagnitude < (camPos - focus.position).sqrMagnitude ? 1f : 0f;
            float score = visibility * 4f + room * 2f + sideOn + npcInFront * 1.5f;
            if (score > bestScore) { bestScore = score; best = camPos; }
        }
        return best;
    }

    // Ground distance from a point to a vehicle's sweep, with the path extended at both
    // ends by half a vehicle so the camera can't sit just past either end.
    private static float DistanceToSweep(Vector3 point, LateralSweepHazard sweep)
    {
        Vector3 a = sweep.PathStartWorld, b = sweep.PathEndWorld;
        a.y = b.y = point.y = 0f;
        Vector3 ab = b - a;
        float len = ab.magnitude;
        if (len < 0.01f) return (point - a).magnitude;
        Vector3 dir = ab / len;
        float t = Mathf.Clamp(Vector3.Dot(point - a, dir), -2.5f, len + 2.5f);
        return (point - (a + dir * t)).magnitude;
    }

    private readonly Collider[] overlaps = new Collider[8];

    // Rays that start inside a collider don't hit it, so check the camera spot itself.
    private bool InsideGeometry(Vector3 point, Transform npc, Transform hazard)
    {
        int n = Physics.OverlapSphereNonAlloc(point, 0.2f, overlaps, cameraCollision, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = overlaps[i].transform;
            if (!t.IsChildOf(npc) && !t.IsChildOf(hazard)) return true;
        }
        return false;
    }

    private bool HasLineOfSight(Vector3 from, Vector3 to, Transform npc, Transform hazard)
    {
        Vector3 d = to - from;
        int n = Physics.RaycastNonAlloc(from, d.normalized, hits, d.magnitude, cameraCollision, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform hit = hits[i].collider.transform;
            if (!hit.IsChildOf(npc) && !hit.IsChildOf(hazard)) return false;
        }
        return true;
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

    private float ClearDistance(Vector3 origin, Vector3 direction, float maxDistance, Transform npc, Transform hazard)
    {
        int n = Physics.SphereCastNonAlloc(origin, 0.3f, direction, hits, maxDistance, cameraCollision, QueryTriggerInteraction.Ignore);
        float nearest = maxDistance;
        for (int i = 0; i < n; i++)
        {
            Transform hit = hits[i].collider.transform;
            if (hit.IsChildOf(npc) || hit.IsChildOf(hazard) || hits[i].distance <= 0f) continue;
            nearest = Mathf.Min(nearest, hits[i].distance - wallPadding);
        }
        // Never push past a wall to reach a minimum distance; a close wall just scores low.
        return Mathf.Max(0.3f, nearest);
    }

    private void SetCardText(int nextLeg, float previousSeconds, float nextSeconds, Npc npc)
    {
        if (titleText != null) titleText.text = $"LEG {nextLeg + 1}";
        if (timeText != null)
            timeText.text = $"{nextSeconds:0} SECONDS   (−{previousSeconds - nextSeconds:0})";
        if (epitaphText != null)
            epitaphText.text = npc != null ? $"{npc.DisplayName} didn't make it." : "";
    }

    private IEnumerator FadeCard(float from, float to)
    {
        if (titleCard == null) yield break;
        for (float t = 0f; t < cardFadeSeconds; t += Time.deltaTime)
        {
            titleCard.alpha = Mathf.Lerp(from, to, t / cardFadeSeconds);
            yield return null;
        }
        titleCard.alpha = to;
    }
}
