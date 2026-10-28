using UnityEngine;

/// <summary>Trigger at the far end of a block. Reaching it completes the current leg.</summary>
[RequireComponent(typeof(BoxCollider))]
public class BlockExit : MonoBehaviour
{
    [Tooltip("Found once on Awake if left empty.")]
    [SerializeField] private GameRunner runner;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        if (runner == null) runner = FindFirstObjectByType<GameRunner>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (runner == null) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead) return;
        runner.CompleteLeg();
    }

    private void OnDrawGizmos()
    {
        VolumeOverlap.DrawGizmo(GetComponent<BoxCollider>(), new Color(0.2f, 1f, 0.4f));
    }
}
