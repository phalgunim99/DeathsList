using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// General-purpose interactable for documents, items and simple triggers: a prompt word, optional
/// hold-to-confirm, flag changes and an event. Needs a collider on this object or a child.
/// Documents and dialogue triggers with their own UI can hook <see cref="onInteract"/> or implement
/// <see cref="IInteractable"/> directly.
/// </summary>
public class Interactable : MonoBehaviour, IInteractable
{
    public enum Verb { Read, Take, Open, Sign, Talk }

    [SerializeField] private Verb verb = Verb.Read;
    [Tooltip("Hold the key to confirm. Use for actions that commit, like signing.")]
    [SerializeField] private bool holdToConfirm;
    [SerializeField] private float holdSeconds = 1f;
    [Tooltip("Can only be used once (the prompt disappears afterwards).")]
    [SerializeField] private bool singleUse;
    [Tooltip("Deactivate this object when used (taking an item).")]
    [SerializeField] private bool hideWhenUsed;

    [Header("On interact")]
    [SerializeField] private FlagEffect[] flagEffects = new FlagEffect[0];
    [SerializeField] private UnityEvent onInteract = new UnityEvent();

    private bool used;

    public string Prompt => verb.ToString();
    public bool HoldToConfirm => holdToConfirm;
    public float HoldSeconds => holdSeconds;
    public bool CanInteract => isActiveAndEnabled && !(singleUse && used);
    public UnityEvent OnInteract => onInteract;

    /// <summary>Sets up the interactable from code (e.g. for tests or spawned items).</summary>
    public void Configure(Verb verb, bool holdToConfirm, bool singleUse, bool hideWhenUsed, params FlagEffect[] effects)
    {
        this.verb = verb; this.holdToConfirm = holdToConfirm; this.singleUse = singleUse;
        this.hideWhenUsed = hideWhenUsed; flagEffects = effects ?? new FlagEffect[0];
    }

    private void Reset() => holdToConfirm = verb == Verb.Sign;
    private void OnValidate() { if (verb == Verb.Sign && holdSeconds <= 0f) holdSeconds = 1f; }

    public void Interact(Interactor interactor)
    {
        if (!CanInteract) return;
        used = true;
        foreach (var e in flagEffects) e.Apply();
        onInteract.Invoke();
        if (hideWhenUsed) gameObject.SetActive(false);
    }
}
