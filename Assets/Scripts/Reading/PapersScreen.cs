using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Papers screen, the game's only inventory: Tab opens it in any scene, and the game keeps running while it
/// is open. Lists every document the player holds (click, or up/down and Enter, to reopen one; Tab then closes
/// the document again) and the lines they have marked. Shows nothing about what has or hasn't been read.
/// </summary>
public class PapersScreen : MonoBehaviour
{
    [SerializeField] private KeyCode key = KeyCode.Tab;
    [SerializeField] private Color backdrop = new Color(0.03f, 0.03f, 0.035f, 0.97f);
    [SerializeField] private Color paper = new Color(0.86f, 0.85f, 0.8f, 1f);
    [SerializeField] private Color ink = new Color(0.04f, 0.04f, 0.05f, 1f);

    public bool IsOpen { get; private set; }
    private int selected;
    private GUIStyle heading, item, small;

    private void OnEnable()
    {
        StealthDirector.PlayerCaught += OnCaught;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        StealthDirector.PlayerCaught -= OnCaught;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnCaught(GuardPerception g, Vector3 at) => SetOpen(false);
    private void OnSceneLoaded(Scene s, LoadSceneMode m) => SetOpen(false);

    public void SetOpen(bool open)
    {
        if (open == IsOpen) return;
        if (open)
        {
            // Not while caught or with no player in the scene.
            var player = FindAnyObjectByType<PlayerController>();
            if (player == null || player.IsDead || !player.InputEnabled) return;
        }
        IsOpen = open;
        if (open) { InputLock.Acquire(this); selected = 0; }
        else InputLock.Release(this);
    }

    private void Update()
    {
        var viewer = DocumentViewer.Instance;
        bool reading = viewer != null && viewer.IsOpen;
        // A document opened from here closes with Tab and comes back to this list; that same press mustn't close it.
        bool keyUsedByViewer = viewer != null && (viewer.ClosedOnFrame == Time.frameCount || (reading && viewer.CloseKey == key));
        if (Input.GetKeyDown(key) && !keyUsedByViewer && !(reading && !IsOpen)) SetOpen(!IsOpen);
        if (!IsOpen || reading) return;

        int count = HeldCount();
        if (count == 0) return;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) selected = (selected + 1) % count;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) selected = (selected + count - 1) % count;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) OpenHeld(selected);
    }

    private static int HeldCount()
    {
        int n = 0;
        foreach (var r in GameState.HeldDocuments()) if (Document.Find(r.documentId) != null) n++;
        return n;
    }

    /// <summary>Reopens the n-th held document; Tab closes it back to this list.</summary>
    public void OpenHeld(int index)
    {
        int i = 0;
        foreach (var r in GameState.HeldDocuments())
        {
            var doc = Document.Find(r.documentId);
            if (doc == null) continue;
            if (i++ == index) { DocumentViewer.Instance.Open(doc, key, false); return; }
        }
    }

    private void OnGUI()
    {
        if (!IsOpen || (DocumentViewer.Instance != null && DocumentViewer.Instance.IsOpen)) return;
        GUI.depth = -5;
        float s = Screen.height / 1080f;
        heading ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
        item ??= new GUIStyle(GUI.skin.label);
        small ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Italic, wordWrap = true };
        heading.fontSize = Mathf.RoundToInt(34 * s); item.fontSize = Mathf.RoundToInt(28 * s); small.fontSize = Mathf.RoundToInt(25 * s);
        foreach (var st in new[] { heading, item, small })
            st.normal.textColor = st.hover.textColor = st.active.textColor = st.focused.textColor = ink;

        var old = GUI.color;
        GUI.color = backdrop;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        float h = Screen.height * 0.84f, w = h / 1.414f;
        var sheet = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
        GUI.color = paper;
        GUI.DrawTexture(sheet, Texture2D.whiteTexture);
        GUI.color = Color.white;

        float x = sheet.x + 60 * s, y = sheet.y + 50 * s, lw = sheet.width - 120 * s;
        DocumentViewer.InkLabel(new Rect(x, y, lw, 40 * s), new GUIContent("PAPERS"), heading, s); y += 56 * s;
        int i = 0;
        foreach (var r in GameState.HeldDocuments())
        {
            var doc = Document.Find(r.documentId);
            if (doc == null) continue;
            var row = new Rect(x, y, lw, 34 * s);
            if (i == selected) { GUI.color = new Color(0, 0, 0, 0.08f); GUI.DrawTexture(row, Texture2D.whiteTexture); GUI.color = Color.white; }
            var label = new GUIContent(string.IsNullOrEmpty(doc.title) ? doc.name : doc.title);
            DocumentViewer.InkLabel(row, label, item, s);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none)) OpenHeld(i);
            y += 38 * s; i++;
        }

        // Marks: the lines the player chose to mark, in their words on the page.
        y += 30 * s;
        DocumentViewer.InkLabel(new Rect(x, y, lw, 40 * s), new GUIContent("MARKS"), heading, s); y += 50 * s;
        foreach (var r in GameState.HeldDocuments())
        {
            var doc = Document.Find(r.documentId);
            if (doc == null) continue;
            foreach (var lineId in r.markedLines)
            {
                var (p, line) = doc.FindLine(lineId);
                if (line == null) continue;
                string text = LineText(doc.pages[p], line);
                float lh = small.CalcHeight(new GUIContent(text), lw);
                DocumentViewer.InkLabel(new Rect(x, y, lw, lh), new GUIContent(text), small, s);
                y += lh + 6 * s;
            }
        }
        GUI.color = old;
    }

    private static string LineText(DocumentPage page, MarkableLine line)
    {
        if (line.textLine >= 0)
        {
            var lines = page.text.Replace("\r", "").Split('\n');
            if (line.textLine < lines.Length) return lines[line.textLine].Trim();
        }
        return line.id;
    }
}
