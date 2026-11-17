using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds CatchConsequence to the Blackridge compound (a "CatchConsequence" object beside StealthDirector) and
/// points its fallback spawn at PlayerSpawn_Cell. Re-runnable: an existing component is reused and only the
/// spawn reference is refreshed, so tuned timings survive. Run Player/Spawn In Cell first to create the spawn.
///
/// BlackridgeBuilder.BuildStealth calls <see cref="Wire"/> too, so a compound rebuild keeps the catch consequence.
/// </summary>
public static class CatchConsequenceSetup
{
    const string ScenePath = "Assets/Scenes/HMP_Blackridge_Compound.unity";

    [MenuItem("Tools/Deaths List/Stealth/Set Up Catch Consequence")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[CatchSetup] Exit Play mode first."); return; }
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var director = Object.FindFirstObjectByType<StealthDirector>();
        if (director == null) { Debug.LogError("[CatchSetup] No StealthDirector in the scene; nothing to hook."); return; }

        var spawn = GameObject.Find(PrisonerSpawn.SpawnName);
        if (spawn == null)
            Debug.LogWarning($"[CatchSetup] No '{PrisonerSpawn.SpawnName}' in the scene; run Tools > Deaths List > Player > Spawn In Cell, then this again.");
        var consequence = Wire(director, spawn != null ? spawn.transform : null, out bool created);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = consequence.gameObject;
        Debug.Log($"[CatchSetup] {(created ? "Added" : "Updated")} CatchConsequence on '{consequence.name}', fallback spawn " +
                  $"{(spawn != null ? $"'{PrisonerSpawn.SpawnName}' at {spawn.transform.position}" : "NOT set")}.", consequence);
    }

    /// <summary>
    /// Finds or creates the CatchConsequence beside <paramref name="director"/> and sets its fallback spawn.
    /// Edits the open scene only; the caller saves.
    /// </summary>
    public static CatchConsequence Wire(StealthDirector director, Transform fallbackSpawn, out bool created)
    {
        var consequence = Object.FindFirstObjectByType<CatchConsequence>(FindObjectsInactive.Include);
        created = consequence == null;
        if (created)
        {
            var go = new GameObject("CatchConsequence");
            Undo.RegisterCreatedObjectUndo(go, "Add CatchConsequence");
            go.transform.SetParent(director.transform.parent, false);
            go.transform.SetSiblingIndex(director.transform.GetSiblingIndex() + 1);
            consequence = Undo.AddComponent<CatchConsequence>(go);
        }

        var so = new SerializedObject(consequence);
        so.FindProperty("fallbackSpawn").objectReferenceValue = fallbackSpawn;
        so.ApplyModifiedProperties();
        return consequence;
    }
}
