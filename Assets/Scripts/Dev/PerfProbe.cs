using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Playtest probe for a built player. Inert unless the player is launched with -perfprobe. Then, every 5 s, it logs to
/// the player log the scene, the chase phase, average FPS, the worst frame, and the cursor state; and each scene's
/// arrival time. With -perfprobe-autoplay it also plays the flow unattended: New Game from the title, the chase run
/// out with the (idle) player untouchable so the clock reaches the squeeze, and a quit 25 s into the prison.
///   open "Blackridge.app" --args -perfprobe -perfprobe-autoplay
/// </summary>
public class PerfProbe : MonoBehaviour
{
    private string scene;
    private int frames;
    private float windowStart, worst;
    private bool autoplay;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-perfprobe") < 0) return;
        // Measuring unattended: keep running when the window is not in front (players get the project's setting, off).
        Application.runInBackground = true;
        var go = new GameObject("PerfProbe");
        DontDestroyOnLoad(go);
        var probe = go.AddComponent<PerfProbe>();
        probe.autoplay = Array.IndexOf(args, "-perfprobe-autoplay") >= 0;
        Debug.Log($"[PerfProbe] on (autoplay {probe.autoplay}); {Screen.width}x{Screen.height} {Screen.fullScreenMode}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, " +
                  $"GPU {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, vSync {QualitySettings.vSyncCount}, target {Application.targetFrameRate}");
    }

    private void Awake() => SceneManager.sceneLoaded += OnLoaded;
    private void OnDestroy() => SceneManager.sceneLoaded -= OnLoaded;

    private void OnLoaded(Scene s, LoadSceneMode mode)
    {
        Debug.Log($"[PerfProbe] scene {s.name} loaded at {Time.realtimeSinceStartup:F2}s");
        Flush();
        scene = s.name;
        if (!autoplay) return;
        if (s.name == "Title") StartCoroutine(PressNewGame());
        if (s.name == "Prologue_Chase") StartCoroutine(Untouchable());
        if (s.name == "HMP_Blackridge_Compound") StartCoroutine(QuitAfter(25f));
    }

    private void Update()
    {
        if (scene == null) scene = SceneManager.GetActiveScene().name;
        frames++;
        worst = Mathf.Max(worst, Time.unscaledDeltaTime);
        if (Time.realtimeSinceStartup - windowStart >= 5f) Flush();
    }

    private void Flush()
    {
        float span = Time.realtimeSinceStartup - windowStart;
        if (frames > 0 && span > 0.5f)
        {
            string phase = ChaseDirector.Instance != null ? $" {ChaseDirector.Instance.CurrentPhase} clock {ChaseDirector.Instance.Clock:F0}, hunters {HunterBrain.All.Count}" : "";
            Debug.Log($"[PerfProbe] {scene}{phase}: {frames / span:F1} fps avg, worst frame {worst * 1000f:F0} ms, cursor {Cursor.lockState}/{(Cursor.visible ? "visible" : "hidden")}, master volume {AudioListener.volume:F2}");
        }
        frames = 0; worst = 0f; windowStart = Time.realtimeSinceStartup;
    }

    private IEnumerator PressNewGame()
    {
        yield return new WaitForSecondsRealtime(6f);
        if (GameFlow.Instance != null && GameFlow.Instance.Current == "Title")
        {
            Debug.Log("[PerfProbe] autoplay: New Game");
            GameFlow.Instance.NewGame();
        }
    }

    private IEnumerator Untouchable()
    {
        while (ChaseDirector.Instance == null) yield return null;
        var f = typeof(ChaseDirector).GetField("contactDistance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (f != null) f.SetValue(ChaseDirector.Instance, -1f);
        Debug.Log("[PerfProbe] autoplay: chase contact off (the idle player is not taken), letting the clock run");
    }

    private IEnumerator QuitAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        Flush();
        Debug.Log("[PerfProbe] autoplay: done, quitting");
        Application.Quit();
    }
}
