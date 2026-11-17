using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Gives the Blackridge compound an ending: an "Escape" group under Stealth holding the EscapeObjectives component,
/// the cell-house volume (beat 1), the transfer papers on the Records Annex desk (beat 2) and the gate volume at the
/// sally port's inner gate (beat 3). Re-runnable: the group is rebuilt each time. The papers Document asset is
/// created once and never overwritten, so edits to its text survive. BlackridgeBuilder.BuildStealth calls
/// <see cref="Build"/> too, so a compound rebuild recreates it.
///
/// Geometry (BlackridgeBuilder): cell house x 50-170, z 10-35, roof 17.4 m, service tunnels below its floor.
/// Records Annex x 80-100, z 47-55, desk top at (81.4, 0.805, 51.5). Sally port between x 188.3 and 207.7, its
/// inner gate open at z ~21 between posts at x 194.8 and 201.2; the transfer van is parked inside at (198, 12).
/// </summary>
public static class EscapeSetup
{
    const string ScenePath = "Assets/Scenes/HMP_Blackridge_Compound.unity";
    const string GroupName = "Escape";
    public const string PapersPath = "Assets/Resources/Documents/TransferOrder_4471.asset";
    const string SheetMaterialPath = "Assets/Blackridge/Materials/M_BR_SignWhite.mat";
    const int IgnoreRaycastLayer = 2;

    static readonly Bounds CellHouse = new Bounds(new Vector3(110f, 8.75f, 22.5f), new Vector3(120f, 18.5f, 25f));
    static readonly Bounds Gate = new Bounds(new Vector3(198f, 1.5f, 19.25f), new Vector3(5.6f, 3f, 4.5f));
    static readonly Vector3 PapersOnDesk = new Vector3(81.45f, 0.811f, 51.3f);

    [MenuItem("Tools/Deaths List/Stealth/Set Up Escape")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[EscapeSetup] Exit Play mode first."); return; }
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var stealth = GameObject.Find("Stealth");
        var objectives = Build(stealth != null ? stealth.transform : null);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = objectives.gameObject;
        Debug.Log($"[EscapeSetup] Built '{objectives.name}': cell-house volume {CellHouse.min}-{CellHouse.max}, gate volume " +
                  $"{Gate.min}-{Gate.max}, papers '{PapersPath}' on the annex desk at {PapersOnDesk}.", objectives);
    }

    /// <summary>Rebuilds the Escape group under <paramref name="parent"/>. Edits the open scene only; the caller saves.</summary>
    public static EscapeObjectives Build(Transform parent)
    {
        var existing = parent != null ? parent.Find(GroupName) : GameObject.Find(GroupName)?.transform;
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        var root = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(root, "Set up escape");
        if (parent != null) root.transform.SetParent(parent, false);

        var cellHouse = Volume(root.transform, "CellHouseVolume", CellHouse);
        var gate = Volume(root.transform, "GateVolume", Gate);
        var papers = EnsurePapers();
        PlacePapers(root.transform, papers);

        var objectives = root.AddComponent<EscapeObjectives>();
        var so = new SerializedObject(objectives);
        so.FindProperty("cellHouseVolume").objectReferenceValue = cellHouse;
        so.FindProperty("gateVolume").objectReferenceValue = gate;
        so.FindProperty("transferPapers").objectReferenceValue = papers;
        so.ApplyModifiedPropertiesWithoutUndo();
        return objectives;
    }

    static BoxCollider Volume(Transform parent, string name, Bounds b)
    {
        var go = new GameObject(name) { layer = IgnoreRaycastLayer };
        go.transform.SetParent(parent, false);
        go.transform.position = b.center;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = b.size;
        return box;
    }

    static void PlacePapers(Transform parent, Document papers)
    {
        var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sheet.name = "TransferPapers";
        sheet.transform.SetParent(parent, false);
        sheet.transform.position = PapersOnDesk;
        sheet.transform.rotation = Quaternion.Euler(0f, 8f, 0f);
        sheet.transform.localScale = new Vector3(0.21f, 0.012f, 0.297f);
        var r = sheet.GetComponent<MeshRenderer>();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SheetMaterialPath);
        if (mat != null) r.sharedMaterial = mat;
        r.renderingLayerMask = 3u;   // Exterior | Interior
        var di = sheet.AddComponent<DocumentInteractable>();
        var so = new SerializedObject(di);
        so.FindProperty("document").objectReferenceValue = papers;
        so.FindProperty("addToPapers").boolValue = true;
        so.FindProperty("hideWhenTaken").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Created once; never overwritten, so edits to the asset survive re-runs and rebuilds.</summary>
    public static Document EnsurePapers()
    {
        var doc = AssetDatabase.LoadAssetAtPath<Document>(PapersPath);
        if (doc != null) return doc;
        System.IO.Directory.CreateDirectory("Assets/Resources/Documents");
        AssetDatabase.Refresh();

        doc = ScriptableObject.CreateInstance<Document>();
        doc.id = "TransferOrder_4471";
        doc.title = "Transfer order";
        doc.pages.Add(new DocumentPage
        {
            text = "HMP BLACKRIDGE - RECORDS\nORDER FOR TRANSFER OF A PRISONER\n\nPrisoner No. 4471\n" +
                   "From: A Wing, cell A1-04\nTo: Ashford Secure Hospital\nEscort: Corran Secure Transport, vehicle at the sally port\n\n" +
                   "The bearer is to be released to the escort on presentation of this order at the gate.\n\n" +
                   "Authorised: Director, HMP Blackridge",
        });
        AssetDatabase.CreateAsset(doc, PapersPath);
        AssetDatabase.SaveAssets();
        return doc;
    }
}
