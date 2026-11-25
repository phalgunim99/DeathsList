using System.Collections;
using UnityEngine;

/// <summary>
/// The prologue comic's slot, empty for now: it holds (under GameFlow's black) for the configured time and moves on.
/// When the panels arrive, they replace this in the PrologueComic scene and call GameFlow.Advance() when done.
/// </summary>
public class ComicPlaceholder : MonoBehaviour
{
    private IEnumerator Start()
    {
        float hold = GameFlow.Instance != null ? GameFlow.Instance.Config.comicHold : 2f;
        yield return new WaitForSecondsRealtime(hold);
        while (GameFlow.Instance != null && GameFlow.Instance.Busy) yield return null;
        if (GameFlow.Instance != null) GameFlow.Instance.Advance();
    }
}
