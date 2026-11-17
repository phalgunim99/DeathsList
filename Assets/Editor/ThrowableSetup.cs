using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Puts tin mugs (Throwables) around the ground floor of A wing, with one in the player's start cell, and gives
/// the player a ThrowCarrier. Re-runnable: the "Throwables" group is cleared and rebuilt each time, and an existing
/// ThrowCarrier keeps its tuned values. BlackridgeBuilder.BuildStealth calls the same methods, so a compound
/// rebuild recreates them.
///
/// Spots (cell geometry from BlackridgeBuilder.CellHouse: cell centres x = 67.5 + 2.75k, desk top y 0.82 at
/// cx + 1.0, z 14.65 on the south side; cell floor y 0.05):
///   cell A1-04 (start): one on the floor just inside the door, in view; one on the desk
///   cell A1-07 (open): one on the desk
///   atrium floor between the A-wing cells and the gantry stairs: one
/// </summary>
public static class ThrowableSetup
{
    const string ScenePath = "Assets/Scenes/HMP_Blackridge_Compound.unity";
    const string GroupName = "Throwables";
    const string MaterialPath = "Assets/Blackridge/Materials/M_BR_Stainless.mat";
    const uint RenderingLayers = 3u;   // Exterior | Interior

    static readonly (string name, Vector3 position)[] Spots =
    {
        ("Mug_A1-04_Floor", new Vector3(76.05f, 0.14f, 15.85f)),
        ("Mug_A1-04_Desk",  new Vector3(76.75f, 0.90f, 14.80f)),
        ("Mug_A1-07_Desk",  new Vector3(85.00f, 0.90f, 14.80f)),
        ("Mug_Atrium",      new Vector3(88.00f, 0.14f, 18.60f)),
    };

    [MenuItem("Tools/Deaths List/Stealth/Place Throwables")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Throwables] Exit Play mode first."); return; }
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) { Debug.LogError("[Throwables] No PlayerController in the scene."); return; }
        var stealth = GameObject.Find("Stealth");
        var group = Place(stealth != null ? stealth.transform : null);
        var carrier = AddCarrier(player);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = group.gameObject;
        Debug.Log($"[Throwables] Placed {group.childCount} mugs under '{group.name}'; ThrowCarrier on '{carrier.name}' " +
                  $"(capacity {carrier.Capacity}, force {carrier.ThrowForce} m/s, throw key {carrier.ThrowKey}).", group);
    }

    /// <summary>Clears and rebuilds the Throwables group under <paramref name="parent"/>. Edits the open scene only.</summary>
    public static Transform Place(Transform parent)
    {
        var existing = parent != null ? parent.Find(GroupName) : GameObject.Find(GroupName)?.transform;
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        var group = new GameObject(GroupName).transform;
        Undo.RegisterCreatedObjectUndo(group.gameObject, "Place throwables");
        if (parent != null) group.SetParent(parent, false);

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        foreach (var (name, position) in Spots) MakeMug(name, position, group, material);
        return group;
    }

    /// <summary>Adds a ThrowCarrier to the player if it has none. Edits the open scene only.</summary>
    public static ThrowCarrier AddCarrier(PlayerController player)
    {
        var carrier = player.GetComponent<ThrowCarrier>();
        return carrier != null ? carrier : Undo.AddComponent<ThrowCarrier>(player.gameObject);
    }

    static void MakeMug(string name, Vector3 position, Transform parent, Material material)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = position;

        // A tin mug: 8 cm across, 10 cm tall. The cylinder primitive is 2 units tall, 1 across.
        var visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        visual.name = "Body";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = new Vector3(0.08f, 0.05f, 0.08f);
        var renderer = visual.GetComponent<MeshRenderer>();
        if (material != null) renderer.sharedMaterial = material;
        renderer.renderingLayerMask = RenderingLayers;

        // A larger trigger so the Interactor's centre ray finds it; the solid collider stays mug-sized.
        var pickup = root.AddComponent<SphereCollider>();
        pickup.isTrigger = true;
        pickup.radius = 0.18f;

        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        root.AddComponent<Throwable>();
    }
}
