using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sets up the game's running order (see GameFlow): the config asset (created once, never overwritten; the arrest
/// panels are filled in if it has none), the PrologueComic scene (rebuilt each time), and Build Settings in play
/// order. Re-runnable.
/// Tools > Blackridge > Game Flow > Set Up; Set Prison Spawn From Scene View moves the prison entry point.
/// </summary>
public static class GameFlowBuilder
{
    const string ConfigDir = "Assets/Flow/Resources";
    const string ConfigPath = ConfigDir + "/GameFlow.asset";
    const string ComicScene = "Assets/Scenes/PrologueComic.unity";

    [MenuItem("Tools/Blackridge/Game Flow/Set Up")]
    public static void SetUp()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[GameFlow] Exit Play mode first."); return; }
        var config = EnsureConfig();
        SetArrestPanels(config);
        BuildComicScene();
        SetBuildScenes(config);
    }

    public static GameFlowConfig EnsureConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<GameFlowConfig>(ConfigPath);
        if (config != null) return config;
        Directory.CreateDirectory(ConfigDir);
        AssetDatabase.Refresh();
        config = ScriptableObject.CreateInstance<GameFlowConfig>();
        AssetDatabase.CreateAsset(config, ConfigPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[GameFlow] Created {ConfigPath}");
        return config;
    }

    const string PanelDir = "Assets/Art/Prologue";
    const string ComicScriptPath = PanelDir + "/prologue_panels.json";
    const string ComicFontPath = "Assets/Title/Fonts/Inter-Regular SDF.asset";
    /// <summary>With the chase's other synthesised sounds.</summary>
    const string RoomToneDir = "Assets/PrologueChase/Audio";

    static TextAsset ComicScript() => AssetDatabase.LoadAssetAtPath<TextAsset>(ComicScriptPath);
    static TMPro.TMP_FontAsset ComicFont() => AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(ComicFontPath);
    /// <summary>Panel 06's laptop, in the panel's 0-1 space (origin bottom left), padded to be easy to hit.</summary>
    static readonly Rect LaptopHotspot = Rect.MinMaxRect(0.795f, 0.255f, 0.895f, 0.425f);

    static Sprite Panel(int n)
    {
        string path = $"{PanelDir}/panel_{n:00}.jpeg";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogError($"[GameFlow] No sprite at {path} (Texture Type must be Sprite).");
        return sprite;
    }

    /// <summary>
    /// The prologue comic: a black camera and a ComicPlayer with panels 01-17 in order, except 07, which is only
    /// reached by clicking the laptop in 06. Each click counts into prologue_laptop_attempts.
    /// </summary>
    static void BuildComicScene()
    {
        string previous = SceneManager.GetActiveScene().path;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 0;
        camGo.AddComponent<AudioListener>();

        var player = new GameObject("ComicPlayer").AddComponent<ComicPlayer>();
        var so = new SerializedObject(player);
        var panels = so.FindProperty("panels");
        var order = new List<int>();
        for (int n = 1; n <= 17; n++) if (n != 7) order.Add(n);
        panels.arraySize = order.Count;
        for (int i = 0; i < order.Count; i++) panels.GetArrayElementAtIndex(i).objectReferenceValue = Panel(order[i]);
        so.FindProperty("hotspotPanel").objectReferenceValue = Panel(6);
        so.FindProperty("hotspot").rectValue = LaptopHotspot;
        so.FindProperty("hotspotShows").objectReferenceValue = Panel(7);
        so.FindProperty("hotspotCounter").stringValue = Flags.PrologueLaptopAttempts.Id;
        so.FindProperty("script").objectReferenceValue = ComicScript();
        so.FindProperty("font").objectReferenceValue = ComicFont();
        so.FindProperty("playOnStart").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ComicScene);
        if (!string.IsNullOrEmpty(previous) && previous != ComicScene) EditorSceneManager.OpenScene(previous);
    }

    /// <summary>The panels after the arrest (18, 19), filled in only when the config has none, so edits survive.</summary>
    static void SetArrestPanels(GameFlowConfig config)
    {
        bool changed = false;
        if (config.arrestPanels == null || config.arrestPanels.Length == 0) { config.arrestPanels = new[] { Panel(18), Panel(19) }; changed = true; }
        if (config.comicScript == null) { config.comicScript = ComicScript(); changed = true; }
        if (config.comicFont == null) { config.comicFont = ComicFont(); changed = true; }
        if (config.roomTone == null) { config.roomTone = ChaseSoundSynth.RoomTone(RoomToneDir); changed = true; }
        if (!changed) return;
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The flow's scenes first, in play order and enabled; anything else already listed stays, unticked.</summary>
    static void SetBuildScenes(GameFlowConfig config)
    {
        var list = new List<EditorBuildSettingsScene>();
        var inFlow = new HashSet<string>();
        foreach (var name in config.sequence)
        {
            string path = FindScene(name);
            if (path == null) { Debug.LogError($"[GameFlow] No scene called '{name}'."); continue; }
            list.Add(new EditorBuildSettingsScene(path, true));
            inFlow.Add(path);
        }
        foreach (var s in EditorBuildSettings.scenes)
            if (!inFlow.Contains(s.path)) list.Add(new EditorBuildSettingsScene(s.path, false));
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("[GameFlow] Build Settings: " + string.Join(", ", System.Linq.Enumerable.Select(list, s => Path.GetFileNameWithoutExtension(s.path) + (s.enabled ? "" : " (off)"))));
    }

    static string FindScene(string name)
    {
        foreach (var guid in AssetDatabase.FindAssets($"t:Scene {name}"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == name && path.StartsWith("Assets/")) return path;
        }
        return null;
    }

    /// <summary>Moves the prison entry to the ground under the Scene view's camera, facing the way it faces.</summary>
    [MenuItem("Tools/Blackridge/Game Flow/Set Prison Spawn From Scene View")]
    public static void SetPrisonSpawnFromSceneView()
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null) { Debug.LogError("[GameFlow] Open a Scene view on the prison first."); return; }
        var t = view.camera.transform;
        Vector3 p = t.position;
        if (Physics.Raycast(p, Vector3.down, out var hit, 50f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * 0.06f;
        var config = EnsureConfig();
        Undo.RecordObject(config, "Set Prison Spawn");
        config.prisonSpawn = p;
        config.prisonSpawnYaw = t.eulerAngles.y;
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        Debug.Log($"[GameFlow] Prison spawn now {p} facing {t.eulerAngles.y:F0} degrees.");
    }
}
