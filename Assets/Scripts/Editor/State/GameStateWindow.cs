using System;
using UnityEditor;
using UnityEngine;

/// <summary>Draws every flag with its current value; shared by the window and the GameState inspector.</summary>
static class GameStateGUI
{
    static GUIStyle changedLabel;

    /// <summary>Flag rows, editable in Play mode. Outside Play mode shows the defaults (or a checkpoint's values).</summary>
    public static void DrawFlags(CheckpointData showSaved = null)
    {
        bool live = Application.isPlaying && GameState.Instance != null;
        changedLabel ??= new GUIStyle(EditorStyles.label) { fontStyle = FontStyle.Bold };

        foreach (var f in Flags.All)
        {
            int value = f.Default;
            if (live) value = GameState.Raw(f);
            else if (showSaved?.state != null)
                foreach (var fv in showSaved.state.flags) if (fv.id == f.Id) f.TryParse(fv.value, out value);

            using (new EditorGUILayout.HorizontalScope())
            {
                bool changed = value != f.Default;
                EditorGUILayout.LabelField(f.Id, changed ? changedLabel : EditorStyles.label, GUILayout.Width(190));
                string kind = f is CounterFlag c && c.Max != int.MaxValue ? $"{c.Min} to {c.Max}" : f.Kind == FlagKind.Enum ? f.EnumType.Name : f.Kind.ToString();
                EditorGUILayout.LabelField(kind, EditorStyles.miniLabel, GUILayout.Width(70));
                using (new EditorGUI.DisabledScope(!live))
                {
                    int next = value;
                    switch (f.Kind)
                    {
                        case FlagKind.Bool: next = EditorGUILayout.Toggle(value != 0) ? 1 : 0; break;
                        case FlagKind.Counter: next = EditorGUILayout.IntField(value); break;
                        default: next = Convert.ToInt32(EditorGUILayout.EnumPopup((Enum)Enum.ToObject(f.EnumType, value))); break;
                    }
                    if (live && next != value) GameState.SetRaw(f, next);
                }
            }
        }
    }

    /// <summary>Every document record: held, signed, per-page open counts and times, marks. Play mode only.</summary>
    public static void DrawDocuments()
    {
        if (!Application.isPlaying || GameState.Instance == null) return;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Documents", EditorStyles.boldLabel);
        if (GameState.Instance.Documents.Count == 0) EditorGUILayout.LabelField("None opened yet", EditorStyles.miniLabel);
        foreach (var r in GameState.Instance.Documents)
        {
            var doc = Document.Find(r.documentId);
            int pageCount = doc != null ? doc.pages.Count : r.pages.Count;
            string signed = r.signed ? $", signed on page {r.signedOnPage + 1} having read [{string.Join(", ", r.pagesReadWhenSigned.ConvertAll(p => (p + 1).ToString()))}]" : "";
            EditorGUILayout.LabelField($"{(doc != null && !string.IsNullOrEmpty(doc.title) ? doc.title : r.documentId)}{(r.held ? " (in Papers)" : "")}{signed}", EditorStyles.label);
            using (new EditorGUI.IndentLevelScope())
            {
                for (int i = 0; i < pageCount; i++)
                {
                    var p = i < r.pages.Count ? r.pages[i] : null;
                    string line = p == null || p.timesOpened == 0 ? "never opened"
                        : $"opened {p.timesOpened}x, {p.totalSeconds:0.00} s total, longest {p.longestSeconds:0.00} s{(p.read ? ", read" : "")}";
                    EditorGUILayout.LabelField($"Page {i + 1}", line, EditorStyles.miniLabel);
                }
                if (r.markedLines.Count > 0) EditorGUILayout.LabelField("Marked lines", string.Join(", ", r.markedLines), EditorStyles.miniLabel);
            }
        }
    }

    public static void DrawCheckpointControls()
    {
        bool live = Application.isPlaying && GameState.Instance != null;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!live))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Save checkpoint (F5)")) Checkpoint.Save();
            if (GUILayout.Button("Restart from checkpoint (F9)")) Checkpoint.Restart();
            if (GUILayout.Button("Reset flags")) GameState.Instance.ResetToDefaults();
        }
        var saved = Checkpoint.Read();
        EditorGUILayout.LabelField(saved != null ? $"Checkpoint: {saved.scene}, saved {saved.savedAt}" : "No checkpoint saved", EditorStyles.miniLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Show save file", EditorStyles.miniButton)) EditorUtility.RevealInFinder(Checkpoint.Exists ? Checkpoint.FilePath : Application.persistentDataPath);
            using (new EditorGUI.DisabledScope(!Checkpoint.Exists))
                if (GUILayout.Button("Delete checkpoint", EditorStyles.miniButton)) Checkpoint.Delete();
        }
    }
}

/// <summary>Tools > Deaths List > Game State: every flag and its value at a glance, live in Play mode.</summary>
public class GameStateWindow : EditorWindow
{
    Vector2 scroll;
    bool showSaved;

    [MenuItem("Tools/Deaths List/Game State")]
    static void Open() => GetWindow<GameStateWindow>("Game State");

    void OnEnable() => GameState.FlagChanged += OnFlagChanged;
    void OnDisable() => GameState.FlagChanged -= OnFlagChanged;
    void OnFlagChanged(FlagDef f, int v) => Repaint();
    void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

    void OnGUI()
    {
        bool live = Application.isPlaying && GameState.Instance != null;
        if (!live)
        {
            EditorGUILayout.HelpBox("Not in Play mode: showing default values. Flags can be edited while playing.", MessageType.None);
            showSaved = EditorGUILayout.ToggleLeft("Show the saved checkpoint's values instead", showSaved);
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GameStateGUI.DrawFlags(!live && showSaved ? Checkpoint.Read() : null);
        GameStateGUI.DrawDocuments();
        EditorGUILayout.EndScrollView();
        GameStateGUI.DrawCheckpointControls();
    }
}

[CustomEditor(typeof(GameState))]
public class GameStateEditor : Editor
{
    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Flags", EditorStyles.boldLabel);
        GameStateGUI.DrawFlags();
        GameStateGUI.DrawDocuments();
        GameStateGUI.DrawCheckpointControls();
    }
}

/// <summary>Flag effect picker: a flag dropdown, then only the operations and values that suit its type.</summary>
[CustomPropertyDrawer(typeof(FlagEffect))]
public class FlagEffectDrawer : PropertyDrawer
{
    public override void OnGUI(Rect pos, SerializedProperty prop, GUIContent label)
    {
        var flagProp = prop.FindPropertyRelative("flag");
        var opProp = prop.FindPropertyRelative("op");
        var valueProp = prop.FindPropertyRelative("value");

        var ids = new string[Flags.All.Count];
        for (int i = 0; i < ids.Length; i++) ids[i] = Flags.All[i].Id;
        int index = Array.IndexOf(ids, flagProp.stringValue);

        float w = pos.width;
        var r0 = new Rect(pos.x, pos.y, w * 0.45f, pos.height);
        var r1 = new Rect(pos.x + w * 0.46f, pos.y, w * 0.27f, pos.height);
        var r2 = new Rect(pos.x + w * 0.74f, pos.y, w * 0.26f, pos.height);

        int picked = EditorGUI.Popup(r0, index, ids);
        if (picked != index && picked >= 0) flagProp.stringValue = ids[picked];
        var def = Flags.Find(flagProp.stringValue);
        if (def == null) { EditorGUI.LabelField(r1, index < 0 && !string.IsNullOrEmpty(flagProp.stringValue) ? $"unknown '{flagProp.stringValue}'" : "pick a flag"); return; }

        var op = (FlagOp)opProp.enumValueIndex;
        switch (def.Kind)
        {
            case FlagKind.Bool:
                if (op != FlagOp.SetTrue && op != FlagOp.SetFalse) op = FlagOp.SetTrue;
                op = EditorGUI.Popup(r1, op == FlagOp.SetTrue ? 0 : 1, new[] { "Set True", "Set False" }) == 0 ? FlagOp.SetTrue : FlagOp.SetFalse;
                break;
            case FlagKind.Counter:
                if (op != FlagOp.Increment && op != FlagOp.SetValue) op = FlagOp.Increment;
                op = EditorGUI.Popup(r1, op == FlagOp.Increment ? 0 : 1, new[] { "Add", "Set To" }) == 0 ? FlagOp.Increment : FlagOp.SetValue;
                valueProp.intValue = EditorGUI.IntField(r2, op == FlagOp.Increment && valueProp.intValue == 0 ? 1 : valueProp.intValue);
                break;
            default:
                op = FlagOp.SetValue;
                EditorGUI.LabelField(r1, "Set To");
                valueProp.intValue = Convert.ToInt32(EditorGUI.EnumPopup(r2, (Enum)Enum.ToObject(def.EnumType, valueProp.intValue)));
                break;
        }
        opProp.enumValueIndex = (int)op;
    }
}
