using UnityEditor;
using UnityEngine;

/// <summary>Editor menu for checking the block without entering Play mode.</summary>
public static class BlockTools
{
    [MenuItem("Tools/Deaths List/Validate Hand-Placed Hazards")]
    private static void ValidateHandPlaced()
    {
        var spawner = Object.FindFirstObjectByType<HazardSpawner>();
        if (spawner != null) spawner.Clear();
        PathSurvivalValidator.ValidateAll(Object.FindObjectsByType<RoutePath>(FindObjectsSortMode.None), 6.5f, "Hand-placed hazards only");
    }

    [MenuItem("Tools/Deaths List/Preview Procedural Spawn (validated)")]
    private static void Preview()
    {
        var spawner = Object.FindFirstObjectByType<HazardSpawner>();
        if (spawner == null) { Debug.LogWarning("No HazardSpawner in the scene."); return; }
        spawner.SpawnAndValidate(preview: true);
        SceneView.RepaintAll();
    }

    [MenuItem("Tools/Deaths List/Clear Procedural Preview")]
    private static void ClearPreview()
    {
        var spawner = Object.FindFirstObjectByType<HazardSpawner>();
        if (spawner != null) spawner.Clear();
        SceneView.RepaintAll();
    }
}
