using System;
using System.Collections.Generic;

/// <summary>
/// What the player did with one document: whether they hold it, every page's open time, whether and where they
/// signed, and their pencil marks. Kept in <see cref="GameState"/>, saved with checkpoints and carried across scenes.
/// Recorded silently: nothing here is ever shown to the player during play.
/// </summary>
[Serializable]
public class DocumentRecord
{
    /// <summary>A page counts as read once it has been open this long without a break.</summary>
    public const float ReadSeconds = 3f;

    public string documentId;
    public bool held;
    public bool signed;
    public int signedOnPage = -1;   // page showing when signed (0-based), or -1
    public List<int> pagesReadWhenSigned = new List<int>();
    public List<PageRecord> pages = new List<PageRecord>();
    public List<string> markedLines = new List<string>();
    public List<PencilMark> pencilMarks = new List<PencilMark>();
    public bool allReadApplied;
    public List<int> markRulesApplied = new List<int>();

    public PageRecord Page(int index)
    {
        while (pages.Count <= index) pages.Add(new PageRecord());
        return pages[index];
    }

    public bool IsRead(int page) => page < pages.Count && pages[page].read;
    public bool WasOpened(int page) => page < pages.Count && pages[page].timesOpened > 0;
    public bool IsMarked(string lineId) => markedLines.Contains(lineId);

    public int ReadCount(int pageCount)
    {
        int n = 0;
        for (int i = 0; i < pageCount; i++) if (IsRead(i)) n++;
        return n;
    }
}

[Serializable]
public class PageRecord
{
    public int timesOpened;
    public float totalSeconds;
    public float longestSeconds;
    public bool read;
}

/// <summary>A pencil mark where the player clicked. lineId is set when it landed on a markable line.</summary>
[Serializable]
public struct PencilMark
{
    public int page;
    public float y;        // 0-1 down the page
    public string lineId;  // empty for marks on ordinary lines
}
