using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The title screen. Everything fades up from black; New Game asks GameFlow to start the game, Quit closes
/// the player. Continue and Settings are shown but unavailable: there is no save to continue and no settings screen
/// yet. Mouse, or arrow keys and Enter. Built by Tools > Blackridge > Title Screen > Build Scene.
/// </summary>
public class TitleMenu : MonoBehaviour
{
    [SerializeField] private TitleMenuItem newGame;
    [SerializeField] private TitleMenuItem continueGame;
    [SerializeField] private TitleMenuItem settings;
    [SerializeField] private TitleMenuItem quit;
    [Tooltip("Full-screen black over everything, faded out on load.")]
    [SerializeField] private CanvasGroup blackout;
    [SerializeField] private float fadeSeconds = 2f;
    [Tooltip("Shown while the chase loads.")]
    [SerializeField] private TMPro.TMP_Text status;
    [SerializeField] private KeyCode quitKey = KeyCode.Escape;

    private bool loading;

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (status != null) status.text = "";
        continueGame.interactable = false;
        settings.interactable = false;
        newGame.onClick.AddListener(StartNewGame);
        quit.onClick.AddListener(Quit);
        EventSystem.current?.SetSelectedGameObject(newGame.gameObject);
        if (blackout != null) StartCoroutine(Fade(1f, 0f, fadeSeconds));
    }

    private void Update()
    {
        if (loading) return;
        if (Input.GetKeyDown(quitKey)) Quit();
        // Clicking empty space drops keyboard focus; give it back so arrows and Enter still work.
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null
            && (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.Return)))
            EventSystem.current.SetSelectedGameObject(newGame.gameObject);
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        blackout.blocksRaycasts = false;
        for (float t = 0f; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))   // a long first frame pauses the fade, never skips it
        {
            float k = t / seconds;
            blackout.alpha = Mathf.Lerp(from, to, k * k * (3f - 2f * k));
            yield return null;
        }
        blackout.alpha = to;
    }

    /// <summary>New Game: GameFlow takes it from here (fade, the comic's slot, the chase).</summary>
    private void StartNewGame()
    {
        if (loading || GameFlow.Instance == null) return;
        loading = true;
        foreach (var item in new[] { newGame, continueGame, settings, quit }) item.interactable = false;
        GameFlow.Instance.NewGame();
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
