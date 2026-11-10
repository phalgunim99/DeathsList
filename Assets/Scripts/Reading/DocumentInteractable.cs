using UnityEngine;

/// <summary>
/// A document in the world. Interacting (Read) opens it in the <see cref="DocumentViewer"/>; the same key closes
/// it. With addToPapers the player keeps it and can reopen it from the Papers screen in any scene.
/// </summary>
public class DocumentInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private Document document;
    [Tooltip("The player keeps it: it goes into Papers.")]
    [SerializeField] private bool addToPapers = true;
    [Tooltip("Hide this object once the player has taken the document.")]
    [SerializeField] private bool hideWhenTaken;

    public Document Document { get => document; set => document = value; }
    public string Prompt => Verbs.Read;
    public bool HoldToConfirm => false;
    public bool CanInteract => isActiveAndEnabled && document != null && (DocumentViewer.Instance == null || !DocumentViewer.Instance.IsOpen);

    public void Interact(Interactor interactor)
    {
        if (DocumentViewer.Instance == null) return;
        DocumentViewer.Instance.Open(document, interactor != null ? interactor.InteractKey : KeyCode.E, addToPapers);
        if (addToPapers && hideWhenTaken) gameObject.SetActive(false);
    }
}
