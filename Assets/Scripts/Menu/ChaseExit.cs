using UnityEngine;

/// <summary>
/// The chase's end: once the arrest shot has faded to black (the director's Done phase), hands over to GameFlow,
/// which takes it on to the prison. Leaving with Esc twice is GameFlow's too, everywhere. Added by the Prologue
/// Chase builder.
/// </summary>
public class ChaseExit : MonoBehaviour
{
    private bool handedOver;

    private void Update()
    {
        if (handedOver) return;
        var director = ChaseDirector.Instance;
        if (director == null || director.CurrentPhase != ChaseDirector.Phase.Done) return;
        if (GameFlow.Instance == null || GameFlow.Instance.Busy) return;
        handedOver = true;
        GameFlow.Instance.Advance();
    }
}
