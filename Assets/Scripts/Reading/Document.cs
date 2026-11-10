using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A readable document: a title and an ordered list of pages, optionally signable. Lives under a Resources/Documents
/// folder so the Papers screen can reopen it in any scene. What reading, marking and signing do to the game's flags
/// is set here too, so levels need no code for them; the game never shows the player any of it.
/// </summary>
[CreateAssetMenu(menuName = "Deaths List/Document", fileName = "Document")]
public class Document : ScriptableObject
{
    [Tooltip("Stable id used in save files. Defaults to the asset name; don't change it once saves exist.")]
    public string id;
    public string title;
    public List<DocumentPage> pages = new List<DocumentPage>();
    [Tooltip("Can be signed (hold E) from any page, including the first.")]
    public bool canBeSigned;
    [Tooltip("Close the document once it is signed.")]
    public bool closeWhenSigned = true;

    [Header("Flags (applied silently)")]
    [Tooltip("When every page has been read (open 3 seconds).")]
    public FlagEffect[] onAllPagesRead = new FlagEffect[0];
    [Tooltip("When signed.")]
    public FlagEffect[] onSigned = new FlagEffect[0];
    [Tooltip("When signed after every page was read.")]
    public FlagEffect[] onSignedAfterReadingAll = new FlagEffect[0];
    [Tooltip("Sets of lines that, once all marked, change flags (e.g. 7:52 on one page against 8:47 on another).")]
    public List<MarkRule> markRules = new List<MarkRule>();

    public string Id => string.IsNullOrEmpty(id) ? name : id;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id)) id = name;
    }

    /// <summary>The page and line with this id, or (-1, null).</summary>
    public (int page, MarkableLine line) FindLine(string lineId)
    {
        for (int p = 0; p < pages.Count; p++)
            foreach (var l in pages[p].markableLines)
                if (l.id == lineId) return (p, l);
        return (-1, null);
    }

    // ---- Lookup for the Papers screen and save files ----

    private static Dictionary<string, Document> library;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLibrary() => library = null;

    /// <summary>The document with this id from Resources/Documents, or null.</summary>
    public static Document Find(string documentId)
    {
        if (library == null)
        {
            library = new Dictionary<string, Document>();
            foreach (var d in Resources.LoadAll<Document>("Documents")) library[d.Id] = d;
        }
        return documentId != null && library.TryGetValue(documentId, out var doc) ? doc : null;
    }

    /// <summary>Adds a document created at runtime (tests, generated documents) to the lookup.</summary>
    public static void Register(Document doc)
    {
        Find(null);
        library[doc.Id] = doc;
    }
}

[Serializable]
public class DocumentPage
{
    [Tooltip("The page image. Optional: without it the text is set on plain paper.")]
    public Texture2D art;
    [Tooltip("The page's words, one line or paragraph per line. Shown as the page when there is no art, and as the " +
             "typed version (T) over art.")]
    [TextArea(4, 20)] public string text = "";
    public List<MarkableLine> markableLines = new List<MarkableLine>();
    [Tooltip("Applied the first time this page is read (open 3 seconds), e.g. a margin note adding to margin_count.")]
    public FlagEffect[] onRead = new FlagEffect[0];
}

/// <summary>A line the player can mark that puzzle logic cares about.</summary>
[Serializable]
public class MarkableLine
{
    [Tooltip("Id puzzle logic asks about, e.g. \"time_752\".")]
    public string id;
    [Tooltip("Pages without art: which line of the page text this is (0 = first).")]
    public int textLine = -1;
    [Tooltip("Pages with art: where the line sits on the page, 0-1 from the top left.")]
    public Rect area = new Rect(0.1f, 0.1f, 0.8f, 0.04f);
}

[Serializable]
public class MarkRule
{
    [Tooltip("Line ids that must all be marked.")]
    public string[] lines = new string[0];
    public FlagEffect[] effects = new FlagEffect[0];
}
