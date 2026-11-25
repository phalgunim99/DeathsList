using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// 4K stills of the title screen for presentations: F12 saves the current frame at 3840x2160 through
/// ScreenCapture.CaptureScreenshot with a supersize multiplier; Shift+F12 does the same without the menu (the
/// background plate alone). 3840x2160 needs the view to be an exact fraction of it (1920x1080 x2, 1280x720 x3,
/// 960x540 x4); in a built player any other window is switched to 1920x1080 for the capture and back after. In the
/// Editor, set the Game view to 1920x1080 (or 1280x720). Saved to Screenshots/Title in the project (Editor) or
/// Pictures/Blackridge (player).
/// </summary>
public class StillCapture : MonoBehaviour
{
    [SerializeField] private KeyCode captureKey = KeyCode.F12;
    [Tooltip("Hidden while capturing with Shift held.")]
    [SerializeField] private Canvas ui;
    [SerializeField] private int width = 3840, height = 2160;

    private bool busy;
    private string notice;
    private float noticeUntil;
    private GUIStyle style;

    private void Update()
    {
        if (busy || !Input.GetKeyDown(captureKey)) return;
        bool plate = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        StartCoroutine(Capture(plate));
    }

    private IEnumerator Capture(bool plate)
    {
        busy = true;
        int prevW = Screen.width, prevH = Screen.height;
        var prevMode = Screen.fullScreenMode;
        bool resized = false;
        if (Factor() == 0 && !Application.isEditor)
        {
            Screen.SetResolution(width / 2, height / 2, prevMode == FullScreenMode.ExclusiveFullScreen ? prevMode : FullScreenMode.Windowed);
            resized = true;
            for (int i = 0; i < 4 && Factor() == 0; i++) yield return null;
        }
        int k = Factor();
        if (k == 0)
        {
            Say($"Not captured: the view is {Screen.width}x{Screen.height}; it must be 1920x1080, 1280x720 or 960x540 for an exact {width}x{height}.");
            Restore(resized, prevW, prevH, prevMode);
            busy = false;
            yield break;
        }

        string dir = Application.isEditor
            ? Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Screenshots", "Title")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Blackridge");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"Blackridge_Title_{(plate ? "Plate_" : "")}{DateTime.Now:yyyyMMdd_HHmmss}.png");

        notice = null;   // keep the notice out of the frame
        bool uiWas = ui != null && ui.enabled;
        if (plate && ui != null) ui.enabled = false;
        ScreenCapture.CaptureScreenshot(file, k);   // taken at the end of this frame, at k x the view
        yield return null;
        yield return null;
        if (plate && ui != null) ui.enabled = uiWas;
        Restore(resized, prevW, prevH, prevMode);
        Say($"Saved {width}x{height}: {file}");
        busy = false;
    }

    /// <summary>The integer supersize that turns the current view into exactly width x height, or 0.</summary>
    private int Factor()
    {
        if (Screen.width <= 0 || width % Screen.width != 0) return 0;
        int k = width / Screen.width;
        return Screen.height * k == height ? k : 0;
    }

    private static void Restore(bool resized, int w, int h, FullScreenMode mode)
    {
        if (resized) Screen.SetResolution(w, h, mode);
    }

    private void Say(string message)
    {
        Debug.Log("[StillCapture] " + message);
        notice = message;
        noticeUntil = Time.unscaledTime + 3f;
    }

    private void OnGUI()
    {
        if (notice == null || Time.unscaledTime > noticeUntil) return;
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerLeft, fontSize = Mathf.Max(11, Screen.height / 70), normal = { textColor = new Color(1f, 1f, 1f, 0.6f) } };
        GUI.Label(new Rect(Screen.width * 0.02f, 0f, Screen.width * 0.96f, Screen.height * 0.98f), notice, style);
    }
}
