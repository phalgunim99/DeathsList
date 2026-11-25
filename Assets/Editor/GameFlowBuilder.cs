using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sets up the game's running order (see GameFlow): the config asset (created once, never overwritten), the empty
/// PrologueComic scene that holds the comic's slot, and Build Settings in play order. Re-runnable.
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

    /// <summary>The comic's slot: black, nothing in it, and a placeholder that moves on after the configured hold.</summary>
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
        new GameObject("ComicPlaceholder").AddComponent<ComicPlaceholder>();
        EditorSceneManager.SaveScene(scene, ComicScene);
        if (!string.IsNullOrEmpty(previous) && previous != ComicScene) EditorSceneManager.OpenScene(previous);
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
