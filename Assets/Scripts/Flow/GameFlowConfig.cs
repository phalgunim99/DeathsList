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
    public float fadeUp = 1.5f;

    [Header("Chase to the prison")]
    [Tooltip("Black held after the arrest shot, while everything but the rain falls away.")]
    public float chaseEndHold = 2f;
    [Tooltip("Comic panels shown after the arrest, over the rain, before the first card (panels 18 and 19).")]
    public Sprite[] arrestPanels = new Sprite[0];
    [Tooltip("The comic's text (prologue_panels.json), for the arrest panels' lines.")]
    public TextAsset comicScript;
    public TMPro.TMP_FontAsset comicFont;
    [Tooltip("From this arrest panel on (0-based: 1 is panel 19, the custody cell) the rain fades out and only room tone is left.")]
    public int roomTonePanel = 1;
    [Tooltip("The cell's room tone: a faint interior hum (RoomTone_Cell).")]
    public AudioClip roomTone;
    [Range(0f, 1f)] public float roomToneVolume = 0.12f;
    [Tooltip("Seconds for the rain to fade out (and the room tone in) as that panel comes up.")]
    public float rainOutSeconds = 2f;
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
