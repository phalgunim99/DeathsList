using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Full-screen document reader. The game keeps running behind the page: nothing pauses, the world stays audible
/// and guards keep moving, so reading costs time and can get the player caught (which closes the page).
///
/// Pages turn one at a time (D / right arrow / wheel down, A / left arrow / wheel up, or the arrows beside the
/// page). A page counts as read after <see cref="DocumentRecord.ReadSeconds"/> open without a break; every opening
/// and its length is recorded in the document's <see cref="DocumentRecord"/>. Signable documents can be signed from
/// any page by holding the interact key (the Interactor's hold-to-confirm); a tap closes. Left click on the page
/// places or removes a pencil mark. T shows the typed version of a page with art.
/// The viewer never comments on what was or wasn't read.
/// </summary>
public class DocumentViewer : MonoBehaviour
{
    public static DocumentViewer Instance { get; private set; }

    public static event Action<Document> Opened;
    public static event Action<Document> Closed;
    public static event Action<Document, int> Signed;
    public static event Action<Document, string, bool> LineMarked;

    [Tooltip("A press of the closing key shorter than this closes a signable document; longer is the start of a signature.")]
    [SerializeField] private float closeTapSeconds = 0.25f;
    [SerializeField] private KeyCode typedVersionKey = KeyCode.T;
    [SerializeField] private Color backdrop = new Color(0.02f, 0.02f, 0.025f, 0.97f);
    [SerializeField] private Color paper = new Color(0.92f, 0.9f, 0.84f, 1f);
    [SerializeField] private Color ink = new Color(0.04f, 0.04f, 0.05f, 1f);
    [SerializeField] private Color pencil = new Color(0.25f, 0.25f, 0.27f, 0.9f);

    public bool IsOpen => Current != null;
    public Document Current { get; private set; }
    public int PageIndex { get; private set; }
    public DocumentRecord Record { get; private set; }
    /// <summary>How long the current page has been open without a break.</summary>
    public float CurrentPageSeconds => IsOpen ? Time.unscaledTime - pageOpenedAt : 0f;
    public int ClosedOnFrame { get; private set; } = -1;
    public KeyCode CloseKey => closeKey;

    private KeyCode closeKey;
    private bool waitForKeyRelease;
    private float keyDownAt = -1f;
    private float pageOpenedAt, pageTotalBefore, pageLongestBefore;
    private bool showTyped;
    private Interactor interactor;
    private readonly SignAction signAction = new SignAction();
    private readonly List<(Rect rect, string lineId)> lineRects = new List<(Rect, string)>();
    private Rect pageRect;
    private GUIStyle textStyle, arrowStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; Opened = null; Closed = null; Signed = null; LineMarked = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("Reading");
        DontDestroyOnLoad(go);
        go.AddComponent<DocumentViewer>();
        go.AddComponent<PapersScreen>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        signAction.viewer = this;
    }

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

    private void OnCaught(GuardPerception guard, Vector3 at) => Close();
    private void OnSceneLoaded(Scene s, LoadSceneMode m) => Close();

    // ---- Opening and closing ----

    /// <summary>Opens a document at its first page. closeKey is the key that opened it and closes it again.</summary>
    public void Open(Document doc, KeyCode closeKey, bool addToPapers)
    {
        if (doc == null || doc.pages.Count == 0) return;
        if (IsOpen) Close();
        Current = doc;
        Record = GameState.Record(doc.Id);
        if (addToPapers && Record != null && !Record.held) Record.held = true;
        Document.Register(doc);
        this.closeKey = closeKey;
        waitForKeyRelease = Input.GetKey(closeKey);   // the press that opened it isn't a close
        keyDownAt = -1f;
        showTyped = false;
        InputLock.Acquire(this);
        interactor = FindAnyObjectByType<Interactor>();
        UpdateSignFocus();
        ShowPage(0);
        Opened?.Invoke(doc);
        Notify();
    }

    public void Close()
    {
        if (!IsOpen) return;
        EndPage();
        var doc = Current;
        Current = null;
        Record = null;
        if (interactor != null && interactor.Focus == signAction) interactor.Focus = null;
        InputLock.Release(this);
        ClosedOnFrame = Time.frameCount;
        Closed?.Invoke(doc);
    }

    /// <summary>Turns forward (+1) or back (-1) one page.</summary>
    public void Turn(int delta)
    {
        if (!IsOpen) return;
        int next = Mathf.Clamp(PageIndex + delta, 0, Current.pages.Count - 1);
        if (next == PageIndex) return;
        EndPage();
        ShowPage(next);
        Notify();
    }

    private void ShowPage(int index)
    {
        PageIndex = index;
        var rec = Record?.Page(index);
        if (rec != null)
        {
            rec.timesOpened++;
            pageTotalBefore = rec.totalSeconds;
            pageLongestBefore = rec.longestSeconds;
        }
        pageOpenedAt = Time.unscaledTime;
    }

    /// <summary>Brings the open page's time up to date; marks it read and applies its flags at 3 seconds.</summary>
    private void TrackPage()
    {
        var rec = Record?.Page(PageIndex);
        if (rec == null) return;
        float open = Time.unscaledTime - pageOpenedAt;
        rec.totalSeconds = pageTotalBefore + open;
        rec.longestSeconds = Mathf.Max(pageLongestBefore, open);
        if (rec.read || open < DocumentRecord.ReadSeconds) return;

        rec.read = true;
        foreach (var e in Current.pages[PageIndex].onRead) e.Apply();
        if (!Record.allReadApplied && Record.ReadCount(Current.pages.Count) == Current.pages.Count)
        {
            Record.allReadApplied = true;
            foreach (var e in Current.onAllPagesRead) e.Apply();
        }
        Notify();
    }

    private void EndPage() => TrackPage();

    // ---- Signing ----

    private void UpdateSignFocus()
    {
        if (interactor == null) return;
        bool canSign = IsOpen && Current.canBeSigned && Record != null && !Record.signed;
        if (canSign) interactor.Focus = signAction;
        else if (interactor.Focus == signAction) interactor.Focus = null;
    }

    /// <summary>Signs the open document on the current page. Records which pages had been read, silently.</summary>
    public void Sign()
    {
        if (!IsOpen || !Current.canBeSigned || Record == null || Record.signed) return;
        TrackPage();
        Record.signed = true;
        Record.signedOnPage = PageIndex;
        Record.pagesReadWhenSigned.Clear();
        for (int i = 0; i < Current.pages.Count; i++) if (Record.IsRead(i)) Record.pagesReadWhenSigned.Add(i);
        foreach (var e in Current.onSigned) e.Apply();
        if (Record.pagesReadWhenSigned.Count == Current.pages.Count)
            foreach (var e in Current.onSignedAfterReadingAll) e.Apply();
        var doc = Current;
        int page = PageIndex;
        UpdateSignFocus();
        Notify();
        Signed?.Invoke(doc, page);
        if (doc.closeWhenSigned) Close();
    }

    private sealed class SignAction : IInteractable
    {
        public DocumentViewer viewer;
        public string Prompt => Verbs.Sign;
        public bool HoldToConfirm => true;
        public float HoldSeconds => 1f;
        public bool CanInteract => viewer.IsOpen;
        public void Interact(Interactor who) => viewer.Sign();
    }

    // ---- Marking ----

    /// <summary>
    /// Places a pencil mark at a height on a page (0-1 from the top), or removes the mark already there. A mark on a
    /// markable line records that line; otherwise it is an ordinary pencil mark. Returns the line id, if any.
    /// </summary>
    public string ToggleMark(int page, float y, string lineId)
    {
        if (!IsOpen || Record == null) return null;
        const float sameMark = 0.02f;
        int existing = Record.pencilMarks.FindIndex(m => m.page == page && (lineId != null ? m.lineId == lineId : Mathf.Abs(m.y - y) < sameMark));
        if (existing >= 0)
        {
            var removed = Record.pencilMarks[existing];
            Record.pencilMarks.RemoveAt(existing);
            if (!string.IsNullOrEmpty(removed.lineId))
            {
                Record.markedLines.Remove(removed.lineId);
                LineMarked?.Invoke(Current, removed.lineId, false);
            }
            Notify();
            return removed.lineId;
        }
        Record.pencilMarks.Add(new PencilMark { page = page, y = y, lineId = lineId ?? "" });
        if (!string.IsNullOrEmpty(lineId) && !Record.markedLines.Contains(lineId))
        {
            Record.markedLines.Add(lineId);
            LineMarked?.Invoke(Current, lineId, true);
            ApplyMarkRules();
        }
        Notify();
        return lineId;
    }

    /// <summary>Marks a markable line by id (puzzle tests, scripted marks).</summary>
    public bool MarkLine(string lineId)
    {
        if (!IsOpen || Record == null || Record.IsMarked(lineId)) return false;
        var (page, line) = Current.FindLine(lineId);
        if (line == null) return false;
        ToggleMark(page, line.textLine >= 0 ? -1f : line.area.center.y, lineId);
        return true;
    }

    private void ApplyMarkRules()
    {
        for (int i = 0; i < Current.markRules.Count; i++)
        {
            if (Record.markRulesApplied.Contains(i)) continue;
            var rule = Current.markRules[i];
            if (rule.lines.Length == 0 || !Array.TrueForAll(rule.lines, Record.IsMarked)) continue;
            Record.markRulesApplied.Add(i);
            foreach (var e in rule.effects) e.Apply();
        }
    }

    private void Notify()
    {
        if (Record != null) GameState.NotifyDocumentChanged(Record);
    }

    // ---- Input ----

    private void Update()
    {
        if (!IsOpen) return;
        TrackPage();

        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) Turn(1);
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) Turn(-1);
        float wheel = Input.mouseScrollDelta.y;
        if (wheel < -0.1f) Turn(1); else if (wheel > 0.1f) Turn(-1);
        if (Input.GetKeyDown(typedVersionKey)) showTyped = !showTyped;

        if (waitForKeyRelease) { if (!Input.GetKey(closeKey)) waitForKeyRelease = false; return; }
        bool signable = interactor != null && interactor.Focus == signAction;
        if (!signable)
        {
            if (Input.GetKeyDown(closeKey)) Close();
            return;
        }
        // The interact key both signs (hold) and closes (tap).
        if (Input.GetKeyDown(closeKey)) keyDownAt = Time.unscaledTime;
        if (Input.GetKeyUp(closeKey) && keyDownAt >= 0f)
        {
            bool tap = Time.unscaledTime - keyDownAt < closeTapSeconds;
            keyDownAt = -1f;
            if (tap) Close();
        }
    }

    // ---- Drawing ----

    private void OnGUI()
    {
        if (!IsOpen) return;
        GUI.depth = -5;   // over HUD text; under the prompt and the stealth indicator
        var page = Current.pages[PageIndex];
        float scale = Screen.height / 1080f;
        var old = GUI.color;

        GUI.color = backdrop;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);

        // A4 page, as tall as the screen allows.
        float h = Screen.height * 0.9f, w = h / 1.414f;
        if (page.art != null) w = h * page.art.width / page.art.height;
        pageRect = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
        GUI.color = Color.white;
        if (page.art != null) GUI.DrawTexture(pageRect, page.art, ScaleMode.StretchToFill);
        else { GUI.color = paper; GUI.DrawTexture(pageRect, Texture2D.whiteTexture); }

        textStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false, alignment = TextAnchor.UpperLeft };
        textStyle.fontSize = Mathf.RoundToInt(28 * scale);
        // Every state, or the label turns pale while the freed cursor hovers over the page.
        textStyle.normal.textColor = textStyle.hover.textColor = textStyle.active.textColor = textStyle.focused.textColor = ink;
        lineRects.Clear();
        bool drawText = page.art == null || (showTyped && !string.IsNullOrEmpty(page.text));
        if (drawText) DrawText(page, scale);
        else foreach (var l in page.markableLines)
                lineRects.Add((new Rect(pageRect.x + l.area.x * w, pageRect.y + l.area.y * h, l.area.width * w, l.area.height * h), l.id));

        DrawMarks(scale);
        DrawArrows(scale);
        HandleClick();
        GUI.color = old;
    }

    private void DrawText(DocumentPage page, float scale)
    {
        var area = new Rect(pageRect.x + pageRect.width * 0.1f, pageRect.y + pageRect.height * 0.08f, pageRect.width * 0.8f, pageRect.height * 0.84f);
        if (page.art != null)
        {
            GUI.color = new Color(paper.r, paper.g, paper.b, 0.95f);
            GUI.DrawTexture(pageRect, Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
        string[] lines = page.text.Replace("\r", "").Split('\n');
        float y = area.y;
        for (int i = 0; i < lines.Length; i++)
        {
            var content = new GUIContent(lines[i].Length == 0 ? " " : lines[i]);
            float lh = textStyle.CalcHeight(content, area.width);
            var r = new Rect(area.x, y, area.width, lh);
            InkLabel(r, content, textStyle, scale);
            foreach (var l in page.markableLines) if (l.textLine == i) lineRects.Add((r, l.id));
            y += lh + 2 * scale;
        }
    }

    /// <summary>
    /// Text drawn twice, a fraction of a pixel apart. In Linear colour space IMGUI blends glyph edges in linear,
    /// which leaves thin type grey; the second pass brings it up to ink.
    /// </summary>
    public static void InkLabel(Rect r, GUIContent content, GUIStyle style, float scale)
    {
        GUI.Label(r, content, style);
        GUI.Label(new Rect(r.x + 0.6f * Mathf.Max(1f, scale), r.y, r.width, r.height), content, style);
    }

    private void DrawMarks(float scale)
    {
        if (Record == null) return;
        GUI.color = pencil;
        foreach (var m in Record.pencilMarks)
        {
            if (m.page != PageIndex) continue;
            Rect line = default;
            bool onLine = false;
            if (!string.IsNullOrEmpty(m.lineId))
                foreach (var (r, id) in lineRects) if (id == m.lineId) { line = r; onLine = true; }
            float y = onLine ? line.yMax - 3 * scale : pageRect.y + m.y * pageRect.height;
            float x0 = onLine ? line.x : pageRect.x + pageRect.width * 0.1f;
            float x1 = onLine ? line.x + Mathf.Min(line.width, 0.6f * pageRect.width) : pageRect.x + pageRect.width * 0.7f;
            // Underline plus a tick in the margin, like a hand-drawn pencil mark.
            GUI.DrawTexture(new Rect(x0, y, x1 - x0, 2 * scale), Texture2D.whiteTexture);
            var m0 = GUI.matrix;
            GUIUtility.RotateAroundPivot(-35f, new Vector2(x0 - 14 * scale, y - 4 * scale));
            GUI.DrawTexture(new Rect(x0 - 20 * scale, y - 5 * scale, 14 * scale, 2 * scale), Texture2D.whiteTexture);
            GUI.matrix = m0;
        }
    }

    private void DrawArrows(float scale)
    {
        arrowStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        arrowStyle.fontSize = Mathf.RoundToInt(48 * scale);
        arrowStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f, 0.5f);
        GUI.color = Color.white;
        float s = 60 * scale, y = pageRect.center.y - s / 2;
        if (PageIndex > 0 && GUI.Button(new Rect(pageRect.x - s * 1.5f, y, s, s), "‹", arrowStyle)) Turn(-1);
        if (PageIndex < Current.pages.Count - 1 && GUI.Button(new Rect(pageRect.xMax + s * 0.5f, y, s, s), "›", arrowStyle)) Turn(1);
    }

    private void HandleClick()
    {
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 0 || !pageRect.Contains(e.mousePosition)) return;
        string hit = null;
        foreach (var (r, id) in lineRects)
            if (e.mousePosition.y >= r.y - 2 && e.mousePosition.y <= r.yMax + 2) { hit = id; break; }
        ToggleMark(PageIndex, (e.mousePosition.y - pageRect.y) / pageRect.height, hit);
        e.Use();
    }
}
