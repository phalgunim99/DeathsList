using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Flag values as saved to disk.</summary>
[Serializable]
public class GameStateData
{
    public int version = 1;
    public List<FlagValue> flags = new List<FlagValue>();
    public List<DocumentRecord> documents = new List<DocumentRecord>();
}

[Serializable]
public struct FlagValue
{
    public string id;
    public string value;
}

/// <summary>
/// The one object holding every game flag (see <see cref="Flags"/>). Created automatically before the first
/// scene loads and kept across scene changes, so a document read in one level still counts in a later one.
/// Select it under DontDestroyOnLoad in Play mode, or open Tools > Deaths List > Game State, to see every flag.
///
/// Read and write flags through the static helpers: <c>GameState.Get(Flags.HasMat)</c>,
/// <c>GameState.Set(Flags.Route, RouteChoice.Left)</c>, <c>GameState.Add(Flags.MarginCount)</c>.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class GameState : MonoBehaviour
{
    public static GameState Instance { get; private set; }

    /// <summary>Raised whenever a flag's value actually changes.</summary>
    public static event Action<FlagDef, int> FlagChanged;

    [Header("Development shortcuts (editor and development builds)")]
    [SerializeField] private KeyCode saveCheckpointKey = KeyCode.F5;
    [SerializeField] private KeyCode restartFromCheckpointKey = KeyCode.F9;

    private readonly Dictionary<string, int> values = new Dictionary<string, int>();
    private readonly List<DocumentRecord> documents = new List<DocumentRecord>();

    /// <summary>Raised when a document record changes (acquired, page time, signed, marked).</summary>
    public static event Action<DocumentRecord> DocumentChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        FlagChanged = null;
        DocumentChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance == null) new GameObject("GameState").AddComponent<GameState>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        ResetToDefaults();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (Input.GetKeyDown(saveCheckpointKey)) Checkpoint.Save();
        if (Input.GetKeyDown(restartFromCheckpointKey)) Checkpoint.Restart();
    }
#endif

    // ---- Typed access ----

    public static bool Get(BoolFlag flag) => Raw(flag) != 0;
    public static int Get(CounterFlag flag) => Raw(flag);
    public static T Get<T>(EnumFlag<T> flag) where T : struct, Enum => (T)Enum.ToObject(typeof(T), Raw(flag));

    public static void Set(BoolFlag flag, bool value) => SetRaw(flag, value ? 1 : 0);
    public static void Set(CounterFlag flag, int value) => SetRaw(flag, value);
    public static void Add(CounterFlag flag, int delta = 1) => SetRaw(flag, Raw(flag) + delta);
    public static void Set<T>(EnumFlag<T> flag, T value) where T : struct, Enum => SetRaw(flag, Convert.ToInt32(value));

    // ---- Untyped access (inspector, interactable flag effects) ----

    /// <summary>The flag's current value as an int; its default outside Play mode.</summary>
    public static int Raw(FlagDef flag)
    {
        if (Instance == null || flag == null) return flag?.Default ?? 0;
        return Instance.values.TryGetValue(flag.Id, out int v) ? v : flag.Default;
    }

    public static void SetRaw(FlagDef flag, int value)
    {
        if (flag == null) return;
        if (Instance == null) { Debug.LogWarning($"[GameState] Set {flag.Id} ignored: no GameState (not in Play mode)."); return; }
        if (flag.Kind == FlagKind.Bool) value = value != 0 ? 1 : 0;
        if (flag is CounterFlag counter) value = counter.Clamp(value);
        if (flag.Kind == FlagKind.Enum && !Enum.IsDefined(flag.EnumType, value))
        {
            Debug.LogWarning($"[GameState] {value} is not a {flag.EnumType.Name}; {flag.Id} unchanged.");
            return;
        }
        if (Instance.values.TryGetValue(flag.Id, out int old) && old == value) return;
        Instance.values[flag.Id] = value;
        FlagChanged?.Invoke(flag, value);
    }

    // ---- Documents ----

    /// <summary>Every document record, in the order the documents were first seen.</summary>
    public IReadOnlyList<DocumentRecord> Documents => documents;

    /// <summary>The record for a document, created on first use. Null outside Play mode.</summary>
    public static DocumentRecord Record(string documentId)
    {
        if (Instance == null || string.IsNullOrEmpty(documentId)) return null;
        foreach (var r in Instance.documents) if (r.documentId == documentId) return r;
        var rec = new DocumentRecord { documentId = documentId };
        Instance.documents.Add(rec);
        return rec;
    }

    /// <summary>The documents in the player's Papers, in the order they were acquired.</summary>
    public static IEnumerable<DocumentRecord> HeldDocuments()
    {
        if (Instance == null) yield break;
        foreach (var r in Instance.documents) if (r.held) yield return r;
    }

    /// <summary>Puzzle logic: is this line of this document marked?</summary>
    public static bool IsMarked(string documentId, string lineId)
    {
        if (Instance == null) return false;
        foreach (var r in Instance.documents) if (r.documentId == documentId) return r.IsMarked(lineId);
        return false;
    }

    public static void NotifyDocumentChanged(DocumentRecord record) => DocumentChanged?.Invoke(record);

    public void ResetToDefaults()
    {
        documents.Clear();
        values.Clear();
        foreach (var f in Flags.All)
        {
            values[f.Id] = f.Default;
            FlagChanged?.Invoke(f, f.Default);
        }
    }

    // ---- Serialisation ----

    public GameStateData Capture()
    {
        var data = new GameStateData();
        foreach (var f in Flags.All) data.flags.Add(new FlagValue { id = f.Id, value = f.Format(Raw(f)) });
        // Deep copy, so a checkpoint isn't changed by reading that happens after it.
        foreach (var r in documents) data.documents.Add(JsonUtility.FromJson<DocumentRecord>(JsonUtility.ToJson(r)));
        return data;
    }

    /// <summary>Replaces every flag with the saved values. Flags missing from the save take their defaults.</summary>
    public void Restore(GameStateData data)
    {
        ResetToDefaults();
        if (data?.documents != null)
            foreach (var r in data.documents) documents.Add(JsonUtility.FromJson<DocumentRecord>(JsonUtility.ToJson(r)));
        if (data?.flags == null) return;
        foreach (var fv in data.flags)
        {
            var def = Flags.Find(fv.id);
            if (def == null) { Debug.LogWarning($"[GameState] Save has unknown flag '{fv.id}'; ignored."); continue; }
            if (def.TryParse(fv.value, out int v)) SetRaw(def, v);
            else Debug.LogWarning($"[GameState] Save has '{fv.value}' for {fv.id}, which is not a valid {def.Kind}; kept the default.");
        }
    }

    public string ToJson() => JsonUtility.ToJson(Capture(), true);
    public void FromJson(string json) => Restore(JsonUtility.FromJson<GameStateData>(json));
}
