using UnityEngine;

/// <summary>
/// A hinged door: Open / Close. Put this on the hinge (pivot) object with the door's collider on it or a child;
/// the leaf swings about the hinge's local Y axis. While closed its collider blocks interaction line of sight,
/// so nothing behind it shows a prompt.
/// </summary>
public class Door : MonoBehaviour, IInteractable
{
    [SerializeField] private float openAngle = 95f;
    [SerializeField] private float swingSeconds = 0.6f;
    [SerializeField] private bool startOpen;
    [Tooltip("Optional: the door only opens once this bool flag is set (e.g. a key item). Leave empty for none.")]
    [SerializeField] private string requiredFlag = "";

    private Quaternion closedRotation;
    private float t;          // 0 closed .. 1 open
    private bool open;

    public bool IsOpen => open;
    public string Prompt => open ? Verbs.Close : Verbs.Open;
    public bool HoldToConfirm => false;
    public bool CanInteract => isActiveAndEnabled && (string.IsNullOrEmpty(requiredFlag) || GameState.Raw(Flags.Find(requiredFlag)) != 0);

    private void Awake()
    {
        closedRotation = transform.localRotation;
        open = startOpen;
        t = open ? 1f : 0f;
        Apply();
    }

    public void Interact(Interactor interactor) => open = !open;

    private void Update()
    {
        float target = open ? 1f : 0f;
        if (Mathf.Approximately(t, target)) return;
        t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(0.01f, swingSeconds));
        Apply();
    }

    private void Apply()
    {
        float eased = t * t * (3f - 2f * t);
        transform.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * eased, 0f);
    }
}
