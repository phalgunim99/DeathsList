/// <summary>
/// Anything the player can act on: documents, doors, items, dialogue triggers. Implement it on a component of
/// (or a parent of) a collider; the <see cref="Interactor"/> finds it by looking at that collider.
/// </summary>
public interface IInteractable
{
    /// <summary>The single word shown on screen, e.g. <see cref="Verbs.Read"/>.</summary>
    string Prompt { get; }

    /// <summary>True for actions that commit (signing): the key must be held for <see cref="HoldSeconds"/>.</summary>
    bool HoldToConfirm { get; }

    float HoldSeconds => 1f;

    /// <summary>False hides the prompt (e.g. an item already taken).</summary>
    bool CanInteract { get; }

    void Interact(Interactor interactor);
}

/// <summary>The prompt words. Keep prompts to a single word.</summary>
public static class Verbs
{
    public const string Read = "Read";
    public const string Take = "Take";
    public const string Open = "Open";
    public const string Close = "Close";
    public const string Sign = "Sign";
    public const string Talk = "Talk";
}
