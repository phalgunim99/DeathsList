using UnityEngine;

/// <summary>Saves a checkpoint the first time the player walks into this trigger volume.</summary>
[RequireComponent(typeof(Collider))]
public class CheckpointTrigger : MonoBehaviour
{
    [Tooltip("Save only the first time the player enters.")]
    [SerializeField] private bool once = true;
    private bool used;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (used && once) return;
        if (other.GetComponentInParent<PlayerController>() == null) return;
        used = true;
        Checkpoint.Save();
    }
}
