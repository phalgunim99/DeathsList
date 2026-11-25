using UnityEditor;
using UnityEngine;

/// <summary>
/// Carden Road on its own, for the title screen's live backdrop: the same street, lamps, houses, parked cars and
/// tape as the chase, built by the same code and with the same materials, but no police vehicles, officers or
/// stretcher (there are no people in the title shot) and nothing of the rest of the route. The police are only
/// their blue lights, at the far end, for the fog to carry.
/// </summary>
public static partial class PrologueChaseBuilder
{
    /// <summary>False while building the backdrop: Carden Road leaves out the police vehicles and figures.</summary>
    static bool cardenPoliceScene = true;

    /// <summary>
    /// Builds Carden Road into the open scene under a new root and saves its meshes to <paramref name="meshAssetPath"/>.
    /// Returns the root and the three strobe groups (two lights each) where the police vehicles stand in the chase.
    /// Reflection probes are created along the road but not baked; the caller bakes them to its own folder.
    /// </summary>
    internal static (Transform root, Light[][] strobes) BuildCardenBackdrop(string meshAssetPath)
    {
        foreach (var d in new[] { Root, MatDir }) System.IO.Directory.CreateDirectory(d);
        CreateMaterials();
        meshes.Clear(); boxMeshes.Clear();
        lightCount = shadowCount = probeCount = 0;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        root = new GameObject("CardenRoad").transform;
        lightRoot = Child(root, "Lighting");
        probeRoot = Child(root, "ReflectionProbes");
        zoneRoot = Child(root, "Unused_HidingPlaces");
        boundsRoot = Child(root, "Unused_Walls");
        linkRoot = Child(root, "Unused_Links");
        triggerRoot = Child(root, "Unused_Triggers");
        stairRoot = Child(root, "Unused_Stairs");
        binColliders.Clear();

        cardenPoliceScene = false;
        try { BuildCardenRoad(Child(root, "Street")); }
        finally { cardenPoliceScene = true; }

        // The chase's Carden Road probes, so the wet road and car bodies reflect the lamps.
        foreach (float z in new[] { 5f, 25f, 45f, 65f }) Probe($"Carden_z{z:0}", new Vector3(0, 6, z), new Vector3(16, 12, 20));

        // Where the police vehicles stand in the chase: their roof-bar strobes, and nothing else.
        var police = Child(root, "PoliceLights");
        var strobes = new Light[3][];
        var spots = new[] { (new Vector3(-0.4f, 0, 66.2f), false, 0.0f), (new Vector3(1.55f, 0, 72.8f), true, 0.37f), (new Vector3(-1.5f, 0, 79f), true, 0.71f) };
        for (int v = 0; v < spots.Length; v++)
        {
            var (pos, van, phase) = spots[v];
            var group = Child(police, van ? "VanStrobes" : "CarStrobes");
            float barY = (van ? 2.4f : 1.46f) + 0.08f;
            var pair = new Light[2];
            for (int s = 0; s < 2; s++)
                pair[s] = MakeLight(group, s == 0 ? "BlueLeft" : "BlueRight", LightType.Point,
                    pos + new Vector3(s == 0 ? -0.36f : 0.36f, barY + 0.35f, 0), Quaternion.identity, PoliceBlue, 12f, 22f);
            var fl = group.gameObject.AddComponent<FlashingLights>();
            var so = new SerializedObject(fl);
            SetArray(so.FindProperty("groupA"), new Object[] { pair[0] });
            SetArray(so.FindProperty("groupB"), new Object[] { pair[1] });
            so.FindProperty("phase").floatValue = phase;
            so.ApplyModifiedPropertiesWithoutUndo();
            strobes[v] = pair;
        }

        // Drop the chase-only roots the street code needed but left empty.
        foreach (var t in new[] { zoneRoot, boundsRoot, linkRoot, triggerRoot, stairRoot })
            if (t.childCount == 0) Object.DestroyImmediate(t.gameObject);
            else t.gameObject.SetActive(false);

        AssetDatabase.DeleteAsset(meshAssetPath);
        AssetDatabase.CreateAsset(meshes[0], meshAssetPath);
        for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], meshAssetPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Backdrop] Carden Road: {meshes.Count} meshes, {lightCount} lights ({shadowCount} shadowed), {probeCount} probes.");
        return (root, strobes);
    }

    /// <summary>The chase's rain, for the backdrop (parented under the backdrop root).</summary>
    internal static void BuildBackdropRain(Camera cam) => BuildRain(cam);

    internal static Color SodiumColour => Sodium;
    internal static Color PoliceBlueColour => PoliceBlue;
    internal static Color NightColour => Night;
}
