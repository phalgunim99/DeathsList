using UnityEditor;
using UnityEngine;

/// <summary>
/// Detection setup for Blackridge: the shared tuning asset, the player (same build as CoreTest, plus
/// PlayerStealth), the follow camera, the debug readout, and the extra dark zones under the gantries,
/// in doorway recesses and behind pillars and bins.
/// </summary>
public static partial class BlackridgeBuilder
{
    const string TuningPath = Root + "/Stealth/StealthTuning.asset";
    const string StarterChar = "Assets/Starter Assets/Runtime/ThirdPersonController/Character";
    static readonly Vector3 PlayerSpawn = new Vector3(59f, 0.06f, 15f);

    /// <summary>Created once; never overwritten, so tuned values survive rebuilds.</summary>
    internal static StealthTuning EnsureTuning()
    {
        var t = AssetDatabase.LoadAssetAtPath<StealthTuning>(TuningPath);
        if (t != null) return t;
        System.IO.Directory.CreateDirectory(Root + "/Stealth");
        AssetDatabase.Refresh();
        t = ScriptableObject.CreateInstance<StealthTuning>();
        AssetDatabase.CreateAsset(t, TuningPath);
        AssetDatabase.SaveAssets();
        return t;
    }

    static void BuildStealth(Transform parent)
    {
        var tuning = EnsureTuning();
        var player = BuildPlayer(parent, tuning);
        var director = new GameObject("StealthDirector").AddComponent<StealthDirector>();
        director.transform.SetParent(parent, false);
        var dso = new SerializedObject(director);
        dso.FindProperty("tuning").objectReferenceValue = tuning;
        dso.ApplyModifiedPropertiesWithoutUndo();
        // Start in cell A1-04 and respawn there when caught (shared with the Player/Spawn In Cell and
        // Stealth/Set Up Catch Consequence menu items).
        var cellSpawn = PrisonerSpawn.PlaceInCell(player, parent);
        CatchConsequenceSetup.Wire(director, cellSpawn, out _);
        // Mugs to throw, and the means to throw them (shared with Stealth/Place Throwables).
        ThrowableSetup.Place(parent);
        ThrowableSetup.AddCarrier(player);
        // The three escape beats, the gate and the objective line (shared with Stealth/Set Up Escape).
        EscapeSetup.Build(parent);
        new GameObject("StealthFeedback").AddComponent<StealthFeedback>().transform.SetParent(parent, false);
        new GameObject("StealthDebugHUD").AddComponent<StealthDebugHUD>().transform.SetParent(parent, false);
        BuildExtraDarkZones();
        BuildRailingOccluders(Child(parent, "RailingSightOccluders"));
        BuildReadingTest(parent);
    }

    /// <summary>
    /// Thin trigger volumes along the atrium railings: sight rays crossing them lose visibility
    /// (railingTransmission) instead of being blocked, so floor-to-gantry sightlines are only partial.
    /// </summary>
    static void BuildRailingOccluders(Transform parent)
    {
        void Volume(string name, Vector3 a, Vector3 b, float y)
        {
            var go = new GameObject("Railing_" + name) { layer = 1 };
            go.transform.SetParent(parent, false);
            go.transform.position = (a + b) / 2 + Vector3.up * (y + 0.55f);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(Mathf.Max(Mathf.Abs(b.x - a.x), 0.08f), 1.1f, Mathf.Max(Mathf.Abs(b.z - a.z), 0.08f));
            go.AddComponent<SightOccluder>().kind = SightOccluder.Kind.Railing;
        }
        for (int L = 1; L <= 3; L++)
        {
            float y = L * CH_Level, xEnd = L == 1 ? 155.1f : 167.7f;
            foreach (int side in new[] { 0, 1 })
                Volume($"L{L + 1}_{(side == 0 ? "S" : "N")}", new Vector3(52.3f, 0, Mz(18.3f, side)), new Vector3(xEnd, 0, Mz(18.3f, side)), y);
            Volume($"L{L + 1}_Bridge_W", new Vector3(108.6f, 0, 18.3f), new Vector3(108.6f, 0, 26.7f), y);
            Volume($"L{L + 1}_Bridge_E", new Vector3(110.4f, 0, 18.3f), new Vector3(110.4f, 0, 26.7f), y);
            Volume($"L{L + 1}_EndWalk_W", new Vector3(52.3f, 0, 18.3f), new Vector3(52.3f, 0, 26.7f), y);
            Volume($"L{L + 1}_EndWalk_E", new Vector3(xEnd, 0, 18.3f), new Vector3(xEnd, 0, 26.7f), y);
        }
    }

    internal static PlayerController BuildPlayer(Transform parent, StealthTuning tuning)
    {
        var player = new GameObject("Player") { tag = "Player" };
        player.transform.SetParent(parent, false);
        player.transform.SetPositionAndRotation(PlayerSpawn, Quaternion.Euler(0, 90, 0));
        var cc = player.AddComponent<CharacterController>();
        // Radius and skin match PlayerCapsuleSetup: 0.66 m effective width clears the 0.90 m cell doors.
        cc.height = 1.8f; cc.radius = PlayerCapsuleSetup.Radius; cc.center = new Vector3(0, 0.9f, 0);
        cc.slopeLimit = 45f; cc.stepOffset = 0.3f; cc.skinWidth = PlayerCapsuleSetup.SkinWidth;
        player.AddComponent<PlayerController>();
        var interactor = player.AddComponent<Interactor>();
        var prompt = player.AddComponent<InteractionPrompt>();
        var promptSo = new SerializedObject(prompt);
        promptSo.FindProperty("interactor").objectReferenceValue = interactor;
        promptSo.ApplyModifiedPropertiesWithoutUndo();
        var stealth = player.AddComponent<PlayerStealth>();
        var so = new SerializedObject(stealth);
        so.FindProperty("tuning").objectReferenceValue = tuning;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Prisoner model, avatar and controller (shared with Tools/Deaths List/Player/Use Prisoner Model).
        var model = PrisonerPlayerSetup.CreateModel(player.transform);
        var pa = model.AddComponent<PlayerAnimator>();
        var pso = new SerializedObject(pa);
        pso.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerController>();
        var steps = pso.FindProperty("footstepClips");
        steps.arraySize = 10;
        for (int i = 0; i < 10; i++)
            steps.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{StarterChar}/Sfx/Player_Footstep_{i + 1:00}.wav");
        pso.FindProperty("landClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(StarterChar + "/Sfx/Player_Land.wav");
        pso.ApplyModifiedPropertiesWithoutUndo();
        // Lit by both interior and exterior lights (see rendering layers).
        // Recorded as prefab-instance overrides, or saving the scene reverts them to the FBX's mask.
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.renderingLayerMask = InteriorLayer | ExteriorLayer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        var cam = Camera.main;
        if (cam != null)
        {
            var pc = cam.gameObject.AddComponent<PlayerCamera>();
            var cso = new SerializedObject(pc);
            cso.FindProperty("target").objectReferenceValue = player.transform;
            cso.ApplyModifiedPropertiesWithoutUndo();
        }
        return player.GetComponent<PlayerController>();
    }

    static void BuildExtraDarkZones()
    {
        // Under the ground-floor gantries, in the gaps halfway between fluorescents (6 m from the nearest).
        for (int k = 0; k < 20; k++)
        {
            float x = 53 + 6 * k;
            if (x < 66 || x > 154) continue;            // day room and showers are lit rooms
            int litSide = k % 2;                        // ground-floor fixture side at this x
            int darkSide = 1 - litSide;
            DarkPocket($"UnderGantry_{(darkSide == 0 ? "S" : "N")}_x{x:0}", new Vector3(x, 1.2f, Mz(17.4f, darkSide)), new Vector3(4f, 2.4f, 1.8f), 0.15f);
        }

        // Closed doorway recesses on the upper landings, where no fixture is within 4 m.
        for (int L = 1; L <= 3; L++)
            for (int side = 0; side < 2; side++)
                foreach (float x in new[] { 58f, 100f, 118f, 160f })
                {
                    bool lit = false;
                    for (int k = 0; k < 20; k++)
                        if ((k + L) % 2 == side && Mathf.Abs(53 + 6 * k - x) < 4f) lit = true;
                    if (lit) continue;
                    DarkPocket($"DoorRecess_L{L + 1}_{(side == 0 ? "S" : "N")}_x{x:0}", new Vector3(x, L * CH_Level + 1.2f, Mz(16.95f, side)), new Vector3(1.6f, 2.4f, 0.9f), 0.15f);
                }

        // Exterior doorway recesses on the shaded sides of buildings.
        DarkPocket("DoorRecess_Workshops_W", new Vector3(134.3f, 1.2f, 150f), new Vector3(1.2f, 2.4f, 1.8f), 0.2f);
        DarkPocket("DoorRecess_Laundry_W", new Vector3(94.3f, 1.2f, 145f), new Vector3(1.2f, 2.4f, 1.8f), 0.2f);
        DarkPocket("DoorRecess_Records_N", new Vector3(85f, 1.2f, 55.6f), new Vector3(1.8f, 2.4f, 1.2f), 0.2f);
        DarkPocket("DoorRecess_CellHouse_E", new Vector3(170.6f, 1.2f, 31f), new Vector3(1.2f, 2.4f, 1.8f), 0.2f);

        // Behind the dining hall's structural columns.
        foreach (float x in new[] { 96.25f, 102.75f })
            foreach (float z in new[] { 80.5f, 88.5f, 96.5f })
                DarkPocket($"BehindPillar_Dining_x{x:0}_z{z:0}", new Vector3(x, 1.2f, z), new Vector3(1.3f, 2.4f, 1.3f), 0.25f);

        // Behind bins.
        DarkPocket("BehindBins_CellHouseNorth", new Vector3(88.5f, 1.2f, 37.1f), new Vector3(2.6f, 2.4f, 1.2f), 0.2f);
        DarkPocket("BehindBins_Laundry", new Vector3(92.1f, 1.2f, 140.5f), new Vector3(1.2f, 2.4f, 2.6f), 0.2f);
        DarkPocket("BehindBin_Yard_W", new Vector3(12.7f, 1.2f, 80f), new Vector3(1.0f, 2.4f, 1.4f), 0.25f);
        DarkPocket("BehindBin_Yard_E", new Vector3(71.3f, 1.2f, 104f), new Vector3(1.0f, 2.4f, 1.4f), 0.25f);
        DarkPocket("BehindBin_Atrium", new Vector3(62.9f, 1.2f, 22.5f), new Vector3(1.0f, 2.4f, 1.4f), 0.2f);
    }
}
