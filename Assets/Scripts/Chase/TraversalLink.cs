using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A scripted move the player triggers through the <see cref="Interactor"/>: vaulting a gate or fence, climbing a
/// ladder, dropping off a ledge. The player has no jump or climb, so each crossing on the chase route is one of these.
///
/// Every link can be used standing next to it (GrabbableNearby), so a run at a fence shows one prompt without
/// aiming. Vaults use the existing hold-to-confirm with a short hold, so brushing past doesn't fire one.
/// Vault: the obstacle runs along local X (the box's width) and is crossed along local Z, from whichever side
/// the player is on, at the point along it where they stand. The transform sits just above the obstacle's top,
/// so the Interactor's "nearby, in clear sight" test reaches it from either side.
/// Path: the player is carried through the local-space points in order (from the far end first if
/// <see cref="reversible"/> and they are nearer that end).
/// While moving, the CharacterController and PlayerController are off and the transform is driven directly;
/// the Animator plays the Starter Assets jump/fall for the move and lands at the end. Sprint speed carries on.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class TraversalLink : MonoBehaviour, IInteractable
{
    public enum Mode { Vault, Path }

    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FreeFallId = Animator.StringToHash("FreeFall");

    [SerializeField] private string verb = "Vault";
    [SerializeField] private Mode mode = Mode.Vault;
    [Tooltip("Vault: world height of the top of the obstacle.")]
    [SerializeField] private float topHeight = 1.2f;
    [Tooltip("Vault: how far beyond the obstacle's centre line the player lands.")]
    [SerializeField] private float landDistance = 0.85f;
    [Tooltip("Path: points in local space, start to end.")]
    [SerializeField] private Vector3[] points = new Vector3[0];
    [Tooltip("Path: can also be used from the last point back to the first.")]
    [SerializeField] private bool reversible = true;
    [Tooltip("Path: how near (metres) the player must be to an end to use it.")]
    [SerializeField] private float useRadius = 2.2f;
    [Tooltip("Metres per second along the move.")]
    [SerializeField] private float speed = 3.5f;
    [Tooltip("Seconds the interact key is held to vault (0 for a press). Paths are a press.")]
    [SerializeField] private float holdSeconds = 0.2f;
    [Tooltip("What this crossing is, for the flight record: fence, gate, ladder, drop, skip, bridge.")]
    [SerializeField] private string kind = "fence";

    public string Prompt => verb;
    public bool HoldToConfirm => mode == Mode.Vault && holdSeconds > 0f;
    public float HoldSeconds => holdSeconds;
    public bool GrabbableNearby => true;
    public bool CanInteract => !Busy && (mode == Mode.Vault || NearestEnd(PlayerPosition()) >= 0);
    public Mode LinkMode => mode;
    public string Kind => kind;

    /// <summary>True while any link is moving the player.</summary>
    public static bool Busy { get; private set; }
    /// <summary>Raised when the player starts a move over a link.</summary>
    public static event Action<TraversalLink> Used;

    private static PlayerController cachedPlayer;

    private static Vector3 PlayerPosition()
    {
        if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
        return cachedPlayer != null ? cachedPlayer.transform.position : new Vector3(1e6f, 0, 0);
    }

    /// <summary>0 for the first point, 1 for the last, -1 if the player is near neither end.</summary>
    private int NearestEnd(Vector3 p)
    {
        if (points == null || points.Length < 2) return -1;
        float a = Flat(transform.TransformPoint(points[0]) - p);
        float b = reversible ? Flat(transform.TransformPoint(points[points.Length - 1]) - p) : float.MaxValue;
        if (Mathf.Min(a, b) > useRadius) return -1;
        return a <= b ? 0 : 1;
    }

    private static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude + Mathf.Abs(d.y) * 0.5f;

    public void Interact(Interactor interactor)
    {
        var player = interactor.GetComponent<PlayerController>();
        if (player == null || Busy) return;
        var path = BuildPath(player.transform.position);
        if (path.Count < 2) return;
        Used?.Invoke(this);
        player.StartCoroutine(Move(player, path, speed));
    }

    /// <summary>The world-space path for a player standing at <paramref name="from"/>. Public for tests.</summary>
    public List<Vector3> BuildPath(Vector3 from)
    {
        var path = new List<Vector3> { from };
        if (mode == Mode.Path)
        {
            int end = NearestEnd(from);
            if (end < 0) return new List<Vector3>();
            for (int i = 0; i < points.Length; i++)
                path.Add(transform.TransformPoint(points[end == 0 ? i : points.Length - 1 - i]));
            return path;
        }

        var box = GetComponent<BoxCollider>();
        Vector3 local = transform.InverseTransformPoint(from);
        float halfWidth = Mathf.Max(0f, box.size.x * 0.5f - 0.3f);
        float along = Mathf.Clamp(local.x, box.center.x - halfWidth, box.center.x + halfWidth);
        float side = local.z >= 0f ? -1f : 1f;                      // cross to the other side
        Vector3 W(float z) => transform.TransformPoint(new Vector3(along, 0f, z));
        float top = topHeight + 0.12f;
        Vector3 near = W(-side * 0.35f), far = W(side * 0.35f), land = W(side * landDistance);
        near.y = far.y = top;
        land.y = GroundBelow(land, top + 0.5f);
        path.Add(near); path.Add(far); path.Add(land);
        return path;
    }

    /// <summary>World-space ends of this crossing for a mover going the other way (hunters use NavMesh links instead).</summary>
    public Vector3 WorldPoint(int i) => transform.TransformPoint(points[Mathf.Clamp(i, 0, points.Length - 1)]);

    private static float GroundBelow(Vector3 p, float fromHeight)
    {
        var start = new Vector3(p.x, fromHeight, p.z);
        return Physics.Raycast(start, Vector3.down, out var hit, fromHeight + 10f, ~(1 << 2), QueryTriggerInteraction.Ignore)
            ? hit.point.y + 0.02f : p.y;
    }

    private static IEnumerator Move(PlayerController player, List<Vector3> path, float speed)
    {
        Busy = true;
        var cc = player.GetComponent<CharacterController>();
        var anim = player.GetComponentInChildren<Animator>();
        cc.enabled = false;
        player.enabled = false;
        if (anim != null) { anim.SetBool(JumpId, true); anim.SetBool(GroundedId, false); anim.SetBool(FreeFallId, true); }
        var t = player.transform;
        Vector3 flat = path[path.Count - 1] - path[0];
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(flat);

        for (int i = 1; i < path.Count; i++)
        {
            Vector3 a = path[i - 1], b = path[i];
            float duration = Mathf.Max(0.08f, Vector3.Distance(a, b) / Mathf.Max(0.1f, speed));
            for (float e = 0f; e < duration; e += Time.deltaTime)
            {
                if (player.IsDead) break;
                float k = e / duration;
                t.position = Vector3.Lerp(a, b, k * k * (3f - 2f * k));
                yield return null;
            }
            if (player.IsDead) break;
            t.position = b;
        }

        if (anim != null) { anim.SetBool(JumpId, false); anim.SetBool(GroundedId, true); anim.SetBool(FreeFallId, false); }
        player.enabled = true;
        cc.enabled = true;
        Busy = false;
    }

    /// <summary>Abandons a move in progress (death mid-vault): control and collision come back.</summary>
    public static void CancelAll(PlayerController player)
    {
        if (player == null) return;
        player.StopAllCoroutines();
        player.enabled = true;
        player.GetComponent<CharacterController>().enabled = true;
        Busy = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.9f);
        if (mode == Mode.Path && points != null)
            for (int i = 1; i < points.Length; i++)
                Gizmos.DrawLine(transform.TransformPoint(points[i - 1]), transform.TransformPoint(points[i]));
    }
}
