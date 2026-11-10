using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Routine = PrisonCharacter.Routine;
using Role = PrisonCharacter.Role;

/// <summary>
/// Guards and prisoners from npc_casual_set_00 (Humanoid, sharing the pack's body avatars), animated with the
/// Starter Assets Idle and Walk_N clips via Humanoid retargeting. Roles read at a distance by value and
/// silhouette: guards in a dark slate collared shirt over a near-black tee, navy trousers and black shoes;
/// prisoners in a light grey tee, grey trousers and grey trainers.
/// </summary>
public static partial class BlackridgeBuilder
{
    const string PackDir = "Assets/npc_casual_set_00";
    const string PackUrpMats = PackDir + "/MaterialsUPR";
    const string CharDir = Root + "/Characters";
    const string AnimDir = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations";
    const float GuardWalk = 1.35f, PrisonerWalk = 1.1f;

    static readonly List<GameObject> guardPrefabs = new List<GameObject>(), prisonerPrefabs = new List<GameObject>();

    [MenuItem("Tools/Deaths List/Blackridge/Build Guard and Prisoner Prefabs")]
    public static void BuildCharacterPrefabs()
    {
        Directory.CreateDirectory(CharDir);
        AssetDatabase.Refresh();
        var controller = BuildLocomotionController();
        guardPrefabs.Clear(); prisonerPrefabs.Clear();
        var staging = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();   // keeps the open scene untouched

        // Guards: the open-shirt characters (male and female). Prisoners: the plain-tee male characters,
        // with face and hair varied so the yard isn't full of twins.
        string[] guardSources = { "02m_01", "02m_02", "02m_03", "02f_01", "02f_02", "02f_03" };
        for (int i = 0; i < guardSources.Length; i++)
            guardPrefabs.Add(MakeCharacter(staging, $"Guard_{i + 1:00}", guardSources[i], Role.Guard, controller, -1, -1));
        var prisoners = new (string src, int face, int hair)[] { ("01m_01", 1, 6), ("01m_02", 2, 3), ("01m_03", 3, 12), ("01m_01", 4, 1), ("01m_02", 5, 9), ("01m_03", 2, 4) };
        for (int i = 0; i < prisoners.Length; i++)
            prisonerPrefabs.Add(MakeCharacter(staging, $"Prisoner_{i + 1:00}", prisoners[i].src, Role.Prisoner, controller, prisoners[i].face, prisoners[i].hair));
        UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(staging);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Blackridge] Built {guardPrefabs.Count} guard and {prisonerPrefabs.Count} prisoner prefabs in {CharDir}.");
    }

    static AnimatorController BuildLocomotionController()
    {
        string path = CharDir + "/BR_IdleWalk.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter(new AnimatorControllerParameter { name = "MotionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.AddState("Idle");
        idle.motion = LoadClip("Stand--Idle", "Idle");
        var walk = sm.AddState("Walk");
        walk.motion = LoadClip("Locomotion--Walk_N", "Walk_N");
        walk.speedParameterActive = true;
        walk.speedParameter = "MotionSpeed";
        sm.defaultState = idle;
        var go = idle.AddTransition(walk);
        go.hasExitTime = false; go.duration = 0.2f; go.AddCondition(AnimatorConditionMode.Greater, 0.05f, "Speed");
        var stop = walk.AddTransition(idle);
        stop.hasExitTime = false; stop.duration = 0.25f; stop.AddCondition(AnimatorConditionMode.Less, 0.05f, "Speed");
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    static AnimationClip LoadClip(string file, string clip)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{AnimDir}/{file}.anim.fbx"))
            if (o is AnimationClip c && c.name == clip) return c;
        throw new System.Exception($"[Blackridge] Clip {clip} not found in {file}.");
    }

    static GameObject MakeCharacter(UnityEngine.SceneManagement.Scene staging, string name, string source, Role role, AnimatorController ctrl, int face, int hair)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PackDir}/Prefabs/npc_csl_00_character_{source}.prefab");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, staging);
        inst.name = name;
        Dress(inst, role, face, hair);

        var anim = inst.GetComponent<Animator>();
        if (anim.avatar == null || !anim.avatar.isValid || !anim.avatar.isHuman)
            throw new System.Exception($"[Blackridge] {source} has no valid Humanoid avatar.");
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        inst.AddComponent<PrisonCharacter>().Configure(role, Routine.Stand, null, role == Role.Guard ? GuardWalk : PrisonerWalk);
        if (role == Role.Guard) inst.AddComponent<GuardPerception>().Tuning = EnsureTuning();
        var capsule = inst.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0, 0.9f, 0);
        capsule.height = 1.8f;
        capsule.radius = 0.28f;

        string path = $"{CharDir}/{name}.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(inst, path);   // a variant of the pack prefab
        Object.DestroyImmediate(inst);
        return prefab;
    }

    static Material PackMat(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"{PackUrpMats}/{name}.mat");
        if (m == null) throw new System.Exception($"[Blackridge] Missing URP material {name}.");
        return m;
    }

    /// <summary>
    /// The pack's dark tees carry printed graphics (a game controller, a skull). Guards get its plain
    /// tintable tee instead, tinted near-black navy, so the undershirt reads as uniform.
    /// </summary>
    static Material GuardTee(string sex)
    {
        string path = $"{CharDir}/M_Guard_Tee_{sex}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(PackMat($"mtl_npc_csl_tshirt_00{sex}_01_01bw")) { name = $"M_Guard_Tee_{sex}" };
        m.SetColor("_BaseColor", new Color(0.16f, 0.19f, 0.25f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>Swap the pack's Standard materials for its URP ones and apply the role's clothing.</summary>
    static void Dress(GameObject character, Role role, int face, int hair)
    {
        bool guard = role == Role.Guard;
        foreach (var r in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null) mats[i] = PackMat(mats[i].name);
            string n = r.name;
            string s = n.Contains("_00f") ? "f" : "m";
            if (n.Contains("shirtopenrolled"))
            {
                if (!guard) { r.gameObject.SetActive(false); continue; }
                mats[0] = PackMat($"mtl_npc_csl_shirtopenrolled_00{s}_01_01");      // dark slate collared shirt
            }
            else if (n.Contains("tshirt")) mats[0] = guard ? GuardTee(s) : PackMat($"mtl_npc_csl_tshirt_00{s}_01_01bw");
            else if (n.Contains("pants")) mats[0] = PackMat(guard ? $"mtl_npc_csl_pants_00{s}_01_01" : $"mtl_npc_csl_pants_00{s}_01_01bw");
            else if (n.Contains("shoe")) mats[0] = PackMat(guard ? "mtl_npc_csl_shoe_01_00_03" : "mtl_npc_csl_shoe_01_00_01");
            else if (n.Contains("_head") && face > 0 && mats.Length > 1) mats[1] = PackMat($"mtl_npc_hmn_face_01{s}_{face:00}_01");
            else if (n.Contains("hair") && hair > 0) mats[0] = PackMat($"mtl_npc_hair_{hair:00}");
            r.sharedMaterials = mats;
        }
    }

    // ------------------------------------------------------------------ placement

    static void BuildPeople(Transform parent)
    {
        if (guardPrefabs.Count == 0 || prisonerPrefabs.Count == 0) BuildCharacterPrefabs();
        var guards = Child(parent, "Guards");
        var prisoners = Child(parent, "Prisoners");
        int g = 0, p = 0;
        Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        void Guard(string name, bool inside, Routine routine, float yaw, params Vector3[] pts) =>
            Place(guards, guardPrefabs[g++ % guardPrefabs.Count], "Guard_" + name, Role.Guard, inside, routine, yaw, GuardWalk, pts);
        void Prisoner(string name, bool inside, Routine routine, float yaw, params Vector3[] pts) =>
            Place(prisoners, prisonerPrefabs[p++ % prisonerPrefabs.Count], "Prisoner_" + name, Role.Prisoner, inside, routine, yaw, PrisonerWalk, pts);
        const float F = 0.05f;   // interior ground floor height

        // Guards: posts with sightlines, plus patrols along the exposed routes.
        Guard("GuardStation", true, Routine.Stand, 270, V(112.4f, F, 22.5f));
        Guard("Atrium_Patrol", true, Routine.Loop, 0, V(68, F, 20), V(146, F, 20), V(146, F, 25), V(68, F, 25));
        Guard("Gantry2_South", true, Routine.PingPong, 0, V(54, 6.4f, 17.3f), V(166, 6.4f, 17.3f));
        Guard("Gantry1_North", true, Routine.PingPong, 0, V(54, 3.2f, 27.7f), V(154, 3.2f, 27.7f));
        Guard("RecordsDesk", true, Routine.Stand, 0, V(104, F, 53.4f));
        Guard("Gatehouse", true, Routine.Stand, 180, V(178, F, 11f));
        Guard("SallyPort", false, Routine.Stand, 90, V(190.5f, 0, 17.5f));
        Guard("PerimeterWalk", false, Routine.PingPong, 0, V(20, PerimH, 1.4f), V(140, PerimH, 1.4f));
        Guard("Yard_Patrol", false, Routine.Loop, 0, V(14.5f, 0, 71), V(69.8f, 0, 71), V(69.8f, 0, 111.5f), V(14.5f, 0, 111.5f));
        Guard("Dining_Patrol", true, Routine.PingPong, 0, V(89.6f, F, 98), V(89.6f, F, 76.5f), V(109.6f, F, 76.5f), V(109.6f, F, 98));
        Guard("Dining_Servery", true, Routine.Stand, 270, V(110, F, 93.5f));
        Guard("Workshops", true, Routine.Stand, 0, V(160, F, 138.2f));
        Guard("Laundry", true, Routine.Stand, 0, V(102.5f, F, 137.5f));
        Guard("Segregation", true, Routine.PingPong, 0, V(13.5f, F, 154.75f), V(36.5f, F, 154.75f));
        Guard("SouthRoad", false, Routine.PingPong, 0, V(20, 0, 63.5f), V(188, 0, 63.5f));

        // Prisoners: day room, atrium, gantries, cells, yards, dining hall, workshops, laundry.
        Prisoner("DayRoom_Table", true, Routine.Stand, 250, V(55.2f, F, 21.3f));
        Prisoner("DayRoom_Talk", true, Routine.Stand, 160, V(57, F, 23.4f));
        Prisoner("DayRoom_Phone", true, Routine.Stand, 180, V(52.8f, F, 13.6f));
        Prisoner("DayRoom_TV", true, Routine.Stand, 270, V(52.2f, F, 22.5f));
        Prisoner("Atrium_West", true, Routine.PingPong, 0, V(70, F, 23), V(100, F, 23));
        Prisoner("Atrium_East", true, Routine.PingPong, 0, V(118, F, 22), V(146, F, 22));
        Prisoner("Gantry1_Rail", true, Routine.Stand, 0, V(80, 3.2f, 18f));
        Prisoner("Gantry2_Rail", true, Routine.Stand, 180, V(125, 6.4f, 27f));
        Prisoner("Gantry3_Rail", true, Routine.Stand, 0, V(95, 9.6f, 18f));
        Prisoner("Cell_B1-03", true, Routine.Stand, 0, V(CellCentreX(1, 2), F, 15.5f));
        Prisoner("Cell_A2-04", true, Routine.Stand, 0, V(CellCentreX(0, 3), 3.2f, 15.5f));
        Prisoner("Cell_A3-18", true, Routine.Stand, 180, V(CellCentreX(0, 7), 6.4f, 29.5f));

        Prisoner("Yard_PullUps_1", false, Routine.Stand, 180, V(30, 0, 92.9f));
        Prisoner("Yard_PullUps_2", false, Routine.Stand, 0, V(54, 0, 91.1f));
        Prisoner("Yard_Bench_1", false, Routine.Stand, 160, V(22.8f, 0, 74.8f));
        Prisoner("Yard_Bench_2", false, Routine.Stand, 20, V(61.2f, 0, 109.2f));
        Prisoner("Yard_Track", false, Routine.Loop, 0, V(17.5f, 0, 73), V(66, 0, 73), V(66, 0, 108.5f), V(17.5f, 0, 108.5f));
        Prisoner("Yard_Walk", false, Routine.PingPong, 0, V(38, 0, 80), V(46, 0, 104));
        Prisoner("Yard_Group_1", false, Routine.Stand, 40, V(40, 0, 98));
        Prisoner("Yard_Group_2", false, Routine.Stand, 250, V(41.3f, 0, 98.7f));
        Prisoner("Yard_Group_3", false, Routine.Stand, 160, V(40.5f, 0, 99.8f));
        Prisoner("Basketball_1", false, Routine.Stand, 90, V(178, 0, 80.5f));
        Prisoner("Basketball_2", false, Routine.Stand, 60, V(176, 0, 78.5f));
        Prisoner("Basketball_Walk", false, Routine.PingPong, 0, V(162, 0, 84), V(174, 0, 77));

        Prisoner("Dining_Queue_1", true, Routine.Stand, 0, V(110.2f, F, 82f));
        Prisoner("Dining_Queue_2", true, Routine.Stand, 0, V(110.2f, F, 81f));
        Prisoner("Dining_Queue_3", true, Routine.Stand, 0, V(110.2f, F, 80f));
        Prisoner("Dining_Table_1", true, Routine.Stand, 90, V(93, F, 80.5f));
        Prisoner("Dining_Table_2", true, Routine.Stand, 270, V(99.5f, F, 88.5f));
        Prisoner("Workshop_Bench_1", true, Routine.Stand, 0, V(145.5f, F, 140.6f));
        Prisoner("Workshop_Bench_2", true, Routine.Stand, 0, V(154.5f, F, 140.6f));
        Prisoner("Workshop_Bench_3", true, Routine.Stand, 180, V(163.5f, F, 148f));
        Prisoner("Laundry_Folding", true, Routine.Stand, 180, V(100, F, 143.6f));
        Prisoner("Laundry_Washer", true, Routine.Stand, 0, V(97.8f, F, 147.3f));
        Prisoner("Laundry_Table", true, Routine.Stand, 0, V(105, F, 141.4f));
    }

    static void Place(Transform parent, GameObject prefab, string name, Role role, bool inside, Routine routine, float yaw, float speed, Vector3[] pts)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.SetPositionAndRotation(pts[0], Quaternion.Euler(0, routine == Routine.Stand ? yaw : FacingYaw(pts), 0));
        var pc = go.GetComponent<PrisonCharacter>();
        pc.Configure(role, routine, routine == Routine.Stand ? null : pts, speed);
        PrefabUtility.RecordPrefabInstancePropertyModifications(pc);
        // Lit by interior or exterior lights to match where they stand (see rendering layers in the builder).
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = inside ? InteriorLayer : ExteriorLayer;
    }

    static float FacingYaw(Vector3[] pts)
    {
        var d = pts[1] - pts[0];
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    // ------------------------------------------------------------------ verification shots (Play mode)

    [MenuItem("Tools/Deaths List/Blackridge/Capture People Shots (enter Play mode first)")]
    public static void CapturePeopleShots()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Directory.CreateDirectory(ShotDir);
        cam.orthographic = false;
        Shot(cam, "08_people_atrium", new Vector3(52.5f, 1.7f, 21.2f), new Vector3(170, 4.5f, 22.5f));
        Shot(cam, "09_people_yard_distance", new Vector3(72, 4f, 128f), new Vector3(40, 0.5f, 92f));
        Shot(cam, "10_people_dining_closeup", new Vector3(104.6f, 1.65f, 84.2f), new Vector3(110, 1.1f, 81.5f));
        Shot(cam, "11_people_guard_closeup", new Vector3(106.8f, 1.6f, 92.2f), new Vector3(110, 1.1f, 93.5f));
        Debug.Log("[Blackridge] People shots saved.");
    }
}
