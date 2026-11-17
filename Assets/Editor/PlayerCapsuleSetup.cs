using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Narrows the player's CharacterController so it clears the 0.90 m cell doorways with room to steer:
/// radius 0.30 + skin 0.03 a side = 0.66 m effective width, about 12 cm of play each side.
/// Skin width stays at 10% of the radius, as Unity recommends. Re-runnable.
/// BlackridgeBuilder.BuildPlayer uses the same values, so a compound rebuild keeps them.
/// </summary>
public static class PlayerCapsuleSetup
{
    const string ScenePath = "Assets/Scenes/HMP_Blackridge_Compound.unity";
    public const float Radius = 0.30f;
    public const float SkinWidth = 0.03f;

    [MenuItem("Tools/Deaths List/Player/Set Capsule Clearance")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Capsule] Exit Play mode first."); return; }
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var player = Object.FindFirstObjectByType<PlayerController>();
        var cc = player != null ? player.GetComponent<CharacterController>() : null;
        if (cc == null) { Debug.LogError("[Capsule] No PlayerController with a CharacterController in the scene."); return; }

        float oldRadius = cc.radius, oldSkin = cc.skinWidth;
        Undo.RecordObject(cc, "Set capsule clearance");
        cc.radius = Radius;
        cc.skinWidth = SkinWidth;
        PrefabUtility.RecordPrefabInstancePropertyModifications(cc);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Capsule] {player.name}: radius {oldRadius:0.00} -> {cc.radius:0.00}, skin width {oldSkin:0.00} -> {cc.skinWidth:0.00} " +
                  $"(effective width {2 * (cc.radius + cc.skinWidth):0.00} m).", player);
    }
}
