using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Starts the run inside a ground-floor cell of A wing instead of out in the open.
///
/// Cell geometry comes from BlackridgeBuilder.CellHouse: south-wing cells span z 12.75-16.25,
/// centres at x = 67.5 + 2.75k, cell doors on the atrium side at z 16.56. Inside a cell the bunks
/// occupy the -x side and the desk, stool and toilet the +x side, so the clear floor is the middle
/// strip - that is where the spawn sits, about a metre back from the door, facing it.
///
/// Door state is (k + level + side) % 3 == 0 for open, so on this level k = 0, 3, 6, 9 are open.
/// </summary>
public static class PrisonerSpawn
{
    const string ScenePath = "Assets/Scenes/HMP_Blackridge_Compound.unity";
    const string SpawnName = "PlayerSpawn_Cell";

    // A1-04: ground floor, south wing, first run, k = 3 -> door stands open.
    const int CellK = 3;
    static float CellCentreX => 67.5f + 2.75f * CellK;
    static Vector3 SpawnPos => new Vector3(CellCentreX, 0.06f, 15.25f);
    const float SpawnYaw = 0f;          // +Z, looking at the cell door

    [MenuItem("Tools/Deaths List/Player/Spawn In Cell")]
    static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) { Debug.LogError("[Spawn] No PlayerController in the scene."); return; }

        var marker = GameObject.Find(SpawnName);
        if (marker == null)
        {
            marker = new GameObject(SpawnName);
            Undo.RegisterCreatedObjectUndo(marker, "Create cell spawn");
            var stealth = GameObject.Find("Stealth");
            if (stealth != null) marker.transform.SetParent(stealth.transform, true);
        }
        Undo.RecordObject(marker.transform, "Place cell spawn");
        marker.transform.SetPositionAndRotation(SpawnPos, Quaternion.Euler(0f, SpawnYaw, 0f));

        // Move the player there now, so the Scene view shows the start state without entering Play mode.
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;            // CharacterController overrides transform writes
        Undo.RecordObject(player.transform, "Move player to cell");
        player.transform.SetPositionAndRotation(SpawnPos, Quaternion.Euler(0f, SpawnYaw, 0f));
        if (cc != null) cc.enabled = true;

        // Point GameRunner at the marker so every leg restart respawns in the cell.
        var runner = Object.FindFirstObjectByType<GameRunner>();
        if (runner != null)
        {
            var so = new SerializedObject(runner);
            var prop = so.FindProperty("spawnPoint");
            if (prop != null) { prop.objectReferenceValue = marker.transform; so.ApplyModifiedProperties(); }
            else Debug.LogWarning("[Spawn] GameRunner has no 'spawnPoint' field to assign.");
        }
        else Debug.LogWarning("[Spawn] No GameRunner found; the marker is placed but nothing references it.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = marker;
        SceneView.lastActiveSceneView?.FrameSelected();
        Debug.Log($"[Spawn] Player starts in cell A1-{CellK + 1:00} at {SpawnPos}, facing the door. " +
                  $"GameRunner.spawnPoint {(runner != null ? "assigned" : "NOT assigned")}.", marker);
    }
}
