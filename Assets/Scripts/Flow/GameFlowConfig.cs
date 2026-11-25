using UnityEngine;

/// <summary>
/// What GameFlow plays, in order, and how it moves between the steps. One asset, at Resources/GameFlow, created by
/// Tools > Blackridge > Game Flow > Set Up (never overwritten, so edits survive). The scene list here is also the
/// Build Settings order.
/// </summary>
[CreateAssetMenu(menuName = "Blackridge/Game Flow Config", fileName = "GameFlow")]
public class GameFlowConfig : ScriptableObject
{
    [Tooltip("Scene names, in play order. The first is the title.")]
    public string[] sequence = { "Title", "PrologueComic", "Prologue_Chase", "HMP_Blackridge_Compound" };

    [Header("Title to the chase")]
    public float titleFadeOut = 1.5f;
    [Tooltip("Black held after the title has gone, before the next scene.")]
    public float titleBeat = 0.4f;
    [Tooltip("The prologue comic's slot: how long the (empty) placeholder holds.")]
    public float comicHold = 2f;
    public float fadeUp = 1.5f;

    [Header("Chase to the prison")]
    [Tooltip("Black held after the arrest shot, while everything but the rain falls away.")]
    public float chaseEndHold = 2f;
    public float cardFade = 0.8f;
    [TextArea] public string firstCard = "7:55 p.m.\nAccording to the official record, nothing important happened after that.";
    public float firstCardHold = 4f;
    [Tooltip("Pure black after the first card. The rain cuts dead at its start.")]
    public float blackBeat = 1f;
    [TextArea] public string secondCard = "Eight months later.";
    public float secondCardHold = 3f;
    [Tooltip("Black before fading up in the prison.")]
    public float prisonBlack = 2f;

    [Header("Prison entry (placeholder for the cell scene)")]
    [Tooltip("Where the player stands when the prison loads. Tools > Blackridge > Game Flow > Set Prison Spawn From Scene View moves it.")]
    public Vector3 prisonSpawn = new Vector3(57f, 0.06f, 22.5f);
    public float prisonSpawnYaw = 90f;
    public bool prisonFirstPerson = true;

    [Header("Leaving")]
    public float escapeWindow = 2.5f;
    public float returnFade = 1f;
}
