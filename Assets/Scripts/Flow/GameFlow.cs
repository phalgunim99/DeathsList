using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The game's running order, and the only thing that changes scenes: Title, PrologueComic, Prologue_Chase,
/// HMP_Blackridge_Compound (see <see cref="GameFlowConfig"/>). Everything else asks it to move on
/// (<see cref="NewGame"/>, <see cref="Advance"/>, <see cref="ReturnToTitle"/>) and it owns the transitions:
///
///   Title to the chase: fade to black, a beat, the comic's slot (black for now), fade up on the street.
///   Chase to the prison: after the arrest shot, black; everything but the rain falls away; the 7:55 p.m. card;
///   the rain cuts dead into pure black; "Eight months later."; black; fade up in the prison, where the player is
///   placed (first person) and a checkpoint is saved.
///
/// Every load happens under black, with activation held until the scene is ready, so nothing loads in view.
/// Esc twice returns to the title from anywhere (the first press says so). Flags live in GameState, which
/// persists across scenes, so everything the chase records reaches the prison untouched.
///
/// Created automatically before the first scene loads; it works out where it is from the active scene, so any
/// scene can still be played directly in the Editor.
/// </summary>
[DefaultExecutionOrder(-900)]
public class GameFlow : MonoBehaviour
{
    public static GameFlow Instance { get; private set; }
    /// <summary>A step's scene is in place (after placement and, for the prison, the checkpoint).</summary>
    public static event Action<string> SceneEntered;

    public GameFlowConfig Config { get; private set; }
    public bool Busy { get; private set; }
    /// <summary>Transition notes for playtesting: load times, and the worst frame while the screen was visible.</summary>
    public readonly List<string> Log = new List<string>();

    private float black;          // 0 clear, 1 black: drawn over everything
    private string card;
    private float cardAlpha;
    private float escapeArmedUntil = -1f;
    private GUIStyle cardStyle, promptStyle;

    // ---------------------------------------------------------------- lifetime

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; SceneEntered = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance == null) new GameObject("GameFlow").AddComponent<GameFlow>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Config = Resources.Load<GameFlowConfig>("GameFlow");
        if (Config == null)
        {
            Debug.LogWarning("[GameFlow] No Resources/GameFlow config; using defaults. Run Tools > Blackridge > Game Flow > Set Up.");
            Config = ScriptableObject.CreateInstance<GameFlowConfig>();
        }
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public string Current => SceneManager.GetActiveScene().name;
    private int StepOf(string scene) => Array.IndexOf(Config.sequence, scene);
    private string Title => Config.sequence[0];

    // ---------------------------------------------------------------- requests

    /// <summary>From the title: clear every flag and start at the first step after it.</summary>
    public void NewGame()
    {
        if (Busy) return;
        if (GameState.Instance != null) GameState.Instance.ResetToDefaults();
        Advance();
    }

    /// <summary>Move on from the current step to the next, with that step's transition.</summary>
    public void Advance()
    {
        if (Busy) return;
        int step = StepOf(Current);
        if (step < 0 || step + 1 >= Config.sequence.Length)
        {
            Debug.LogWarning($"[GameFlow] '{Current}' has no next step.");
            return;
        }
        string next = Config.sequence[step + 1];
        if (step == 0) StartCoroutine(FromTitle(next));
        else if (next == Config.sequence[Config.sequence.Length - 1]) StartCoroutine(IntoPrison(next));
        else StartCoroutine(Cut(next));
    }

    /// <summary>Back to the title from anywhere: fade out, load it, and let the title fade itself up.</summary>
    public void ReturnToTitle()
    {
        if (Busy || Current == Title) return;
        StartCoroutine(ToTitle());
    }

    // ---------------------------------------------------------------- transitions

    private IEnumerator FromTitle(string next)
    {
        Busy = true;
        yield return Fade(1f, Config.titleFadeOut, true);
        yield return Hold(Config.titleBeat);
        yield return Load(next);
        Busy = false;
        Entered(next);
        // The comic slot holds under black and asks to advance (ComicPlaceholder); a real comic will fade itself up.
    }

    /// <summary>Into a scene from black (the chase, from the comic's slot): load, settle, fade up.</summary>
    private IEnumerator Cut(string next)
    {
        Busy = true;
        if (black < 1f) yield return Fade(1f, Config.titleFadeOut, true);
        yield return Load(next);
        yield return Settle();
        Busy = false;
        Entered(next);
        // Sound comes up with the picture: the fade out of the title took the listener to silence.
        yield return Fade(0f, Config.fadeUp, false, true);
    }

    private IEnumerator IntoPrison(string next)
    {
        Busy = true;
        float started = Time.realtimeSinceStartup;
        // The arrest shot has faded to black. Hold it, and let everything but the rain fall away.
        black = 1f;
        var chaseAudio = FindAnyObjectByType<ChaseAudio>();
        if (chaseAudio != null) chaseAudio.enabled = false;   // it sets every volume each frame
        var rain = new List<AudioSource>();
        var others = new List<(AudioSource src, float vol)>();
        foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (s.clip != null && s.clip.name.StartsWith("Rain_")) rain.Add(s); else others.Add((s, s.volume));
        for (float t = 0f; t < Config.chaseEndHold; t += Step)
        {
            float k = 1f - Mathf.Clamp01(t / (Config.chaseEndHold * 0.75f));
            foreach (var (src, vol) in others) if (src != null) src.volume = vol * k;
            yield return null;
        }
        foreach (var (src, _) in others) if (src != null) src.Stop();

        yield return Card(Config.firstCard, Config.firstCardHold);

        // The rain cuts dead: the silence is the transition. The prison starts loading in it.
        foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) s.Stop();
        AudioListener.volume = 0f;
        var op = SceneManager.LoadSceneAsync(next);
        op.allowSceneActivation = false;
        float loadStart = Time.realtimeSinceStartup, readyAt = -1f;
        StartCoroutine(WhenReady(op, () => readyAt = Time.realtimeSinceStartup));
        yield return Hold(Config.blackBeat);
        yield return Card(Config.secondCard, Config.secondCardHold);

        // Black, the prison comes in under it, and the player is placed and the game saved before it shows.
        float blackStart = Time.realtimeSinceStartup;
        while (op.progress < 0.9f) yield return null;
        float ready = (readyAt > 0f ? readyAt : Time.realtimeSinceStartup) - loadStart;
        float activateStart = Time.realtimeSinceStartup;
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;
        float activate = Time.realtimeSinceStartup - activateStart;
        PlaceInPrison();
        Checkpoint.Save();
        yield return Settle();
        float left = Config.prisonBlack - (Time.realtimeSinceStartup - blackStart);
        if (left > 0f) yield return Hold(left);
        Note($"load {next}: ready {ready:F2}s (during the cards), activation {activate:F2}s (under black); chase -> prison sequence {Time.realtimeSinceStartup - started:F1}s");
        Busy = false;
        Entered(next);
        yield return Fade(0f, Config.fadeUp, false, true);
    }

    private IEnumerator ToTitle()
    {
        Busy = true;
        float vol = AudioListener.volume;
        for (float t = 0f; t < Config.returnFade; t += Step)
        {
            black = Mathf.Max(black, t / Config.returnFade);
            AudioListener.volume = vol * (1f - t / Config.returnFade);
            yield return null;
        }
        black = 1f;
        card = null;
        InputLock.Clear();
        Time.timeScale = 1f;
        yield return Load(Title);
        AudioListener.volume = 1f;
        black = 0f;   // the title fades itself up from its own black
        Busy = false;
        Entered(Title);
    }

    // ---------------------------------------------------------------- pieces

    /// <summary>Loads a scene with activation held until it is ready, timing it.</summary>
    private IEnumerator Load(string scene)
    {
        float t0 = Time.realtimeSinceStartup;
        var op = SceneManager.LoadSceneAsync(scene);
        op.allowSceneActivation = false;
        while (op.progress < 0.9f) yield return null;
        float ready = Time.realtimeSinceStartup - t0;
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;
        Note($"load {scene}: ready {ready:F2}s, active {Time.realtimeSinceStartup - t0:F2}s (under black)");
    }

    /// <summary>A few frames under black after activation, so first-frame work (shaders, Start) never shows.</summary>
    private static IEnumerator WhenReady(AsyncOperation op, Action ready)
    {
        while (op.progress < 0.9f) yield return null;
        ready();
    }

    private static IEnumerator Settle()
    {
        for (int i = 0; i < 4; i++) yield return null;
        yield return new WaitForSecondsRealtime(0.15f);
    }

    /// <summary>
    /// A fade's time step: real time, but never more than 1/30 s, so a long frame (a first frame after launch, a
    /// load) pauses a fade instead of jumping it.
    /// </summary>
    private static float Step => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

    private static IEnumerator Hold(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

    /// <summary>Fades the black overlay. Fading in towards the picture, it records the worst frame time while visible.</summary>
    private IEnumerator Fade(float to, float seconds, bool audioToo, bool audioUp = false)
    {
        float from = black, worst = 0f;
        float vol = AudioListener.volume;
        for (float t = 0f; t < seconds; t += Step)
        {
            float k = t / seconds;
            black = Mathf.Lerp(from, to, k * k * (3f - 2f * k));
            if (audioToo) AudioListener.volume = Mathf.Lerp(vol, 1f - to, k);
            if (audioUp) AudioListener.volume = Mathf.Lerp(0f, 1f, k);
            if (black < 0.98f) worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            yield return null;
        }
        black = to;
        if (audioToo) AudioListener.volume = 1f - to;
        if (audioUp) AudioListener.volume = 1f;
        if (to < from) Note($"fade up on {Current}: worst visible frame {worst * 1000f:F0} ms");
    }

    private IEnumerator Card(string text, float hold)
    {
        card = text;
        for (float t = 0f; t < Config.cardFade; t += Step) { cardAlpha = t / Config.cardFade; yield return null; }
        cardAlpha = 1f;
        yield return Hold(hold);
        for (float t = 0f; t < Config.cardFade; t += Step) { cardAlpha = 1f - t / Config.cardFade; yield return null; }
        cardAlpha = 0f;
        card = null;
    }

    /// <summary>The prison's entry point (a placeholder for the cell scene): stand the player there, first person.</summary>
    private void PlaceInPrison()
    {
        var player = FindAnyObjectByType<PlayerController>();
        if (player == null) { Debug.LogWarning("[GameFlow] No player in the prison."); return; }
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(Config.prisonSpawn, Quaternion.Euler(0f, Config.prisonSpawnYaw, 0f));
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
        var cam = Camera.main != null ? Camera.main.GetComponent<PlayerCamera>() : null;
        if (cam != null)
        {
            if (Config.prisonFirstPerson) cam.SetFirstPerson(true);
            cam.SnapTo(Config.prisonSpawnYaw);
        }
    }

    private void Entered(string scene)
    {
        Note($"entered {scene}");
        SceneEntered?.Invoke(scene);
    }

    private void Note(string line)
    {
        line = $"[{Time.realtimeSinceStartup:F1}] {line}";
        Log.Add(line);
        Debug.Log("[GameFlow] " + line);
    }

    // ---------------------------------------------------------------- Esc twice: back to the title

    private void Update()
    {
        if (Busy || Current == Title || !Input.GetKeyDown(KeyCode.Escape)) return;
        if (Time.unscaledTime < escapeArmedUntil) { escapeArmedUntil = -1f; ReturnToTitle(); }
        else escapeArmedUntil = Time.unscaledTime + Config.escapeWindow;
    }

    // ---------------------------------------------------------------- screen

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -100;   // over the scenes' own fades and text
        float scale = Screen.height / 1080f;
        if (black > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        if (card != null && cardAlpha > 0f)
        {
            // The chase ending's flat type: the bold label, centred, pale.
            if (cardStyle == null) cardStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
            cardStyle.fontSize = Mathf.RoundToInt(30 * scale);
            cardStyle.normal.textColor = new Color(0.92f, 0.94f, 1f, cardAlpha);
            float w = Mathf.Min(Screen.width * 0.8f, 1400f * scale);
            GUI.Label(new Rect((Screen.width - w) / 2f, 0f, w, Screen.height), card.Replace("\n", "\n\n"), cardStyle);
        }
        if (Time.unscaledTime < escapeArmedUntil && !Busy)
        {
            if (promptStyle == null)
                promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, normal = { textColor = new Color(1f, 1f, 1f, 0.8f) } };
            promptStyle.fontSize = Mathf.RoundToInt(24 * scale);
            GUI.Label(new Rect(0f, Screen.height * 0.03f, Screen.width * 0.97f, Screen.height * 0.1f), "Press Esc again to return to the title", promptStyle);
        }
    }
}
