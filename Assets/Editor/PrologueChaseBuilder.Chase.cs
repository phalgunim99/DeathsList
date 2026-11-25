using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using MB = CellBlockBuilder.MB;

/// <summary>
/// The chase itself: the three hunters (Blackridge guard characters with the stock GuardPerception on their own
/// tuning), their squad, the director (clock, checkpoints, death, the ending), the three sightings, the dog, the
/// dark cars, the sound, the police arriving and the arrest. Built by Build Scene with everything else.
/// Tuning assets under Assets/PrologueChase/Chase are created once and never overwritten, so tuning survives rebuilds.
/// </summary>
public static partial class PrologueChaseBuilder
{
    const string ChaseDir = Root + "/Chase";
    const string AudioDir = Root + "/Audio";
    const string GuardDir = "Assets/Blackridge/Characters";
    const string BlackridgeTuning = "Assets/Blackridge/Stealth/StealthTuning.asset";

    /// <summary>No. 14's open door and the stretcher: what Adrian is looking at for the first ten seconds.</summary>
    static readonly Vector3 DoorLook = new Vector3(6.2f, 1.3f, 71f);
    static readonly Vector3[] IntroHunterSpots = { new Vector3(6.1f, 0.1f, 72.6f), new Vector3(3.4f, 0f, 68.8f), new Vector3(-1.6f, 0f, 69.6f) };

    /// <summary>The corridor's centre line, start to end, for "ahead" and "behind".</summary>
    static readonly Vector3[] RouteLine =
    {
        new Vector3(-1.0f, 0, 60f), new Vector3(-6f, 0.1f, 56f), new Vector3(-20f, 0.1f, 56f), new Vector3(-34f, 0.1f, 56f),
        new Vector3(-39f, 0, 56f), new Vector3(-47f, 0, 56f), new Vector3(-55f, 0, 56f), new Vector3(-63f, 0, 56f),
        new Vector3(-67.25f, 0, 56.25f), new Vector3(-75f, 0, 56.25f), new Vector3(-83.6f, 0.12f, 56.3f),
        new Vector3(-88.75f, 0, 70f), new Vector3(-88.75f, 0, 100f), new Vector3(-84.9f, 0.12f, 108.4f),
        new Vector3(-83.2f, 6f, 110f), new Vector3(-83.2f, 6f, 125.6f), new Vector3(-83.2f, 3.6f, 127.3f),
        new Vector3(-68.5f, 3.6f, 136f), new Vector3(-64.8f, 0f, 136f), new Vector3(-58.5f, 0f, 150f),
        new Vector3(-58.5f, -3f, 162f), new Vector3(-58.5f, -3f, 202f), new Vector3(-58.5f, 0f, 212f),
        new Vector3(-58.5f, 0f, 214f), new Vector3(-58.5f, 5.55f, 225.1f), new Vector3(-58.5f, 5.55f, 240f),
        new Vector3(-56.1f, 0.1f, 240f), new Vector3(-40f, 0.1f, 240f), new Vector3(-28f, 0.1f, 250f),
        new Vector3(-28f, 0.04f, 257f), new Vector3(-25f, 0.04f, 275f),
    };

    static void BuildChase(Camera cam)
    {
        Directory.CreateDirectory(ChaseDir);
        AssetDatabase.Refresh();
        var chase = Child(root, "Chase");
        var (hunterTuning, torchTuning, playerTuning) = EnsureChaseTunings();
        var sounds = ChaseSoundSynth.Generate(AudioDir);

        var player = root.GetComponentInChildren<PlayerController>();
        var stealth = player.GetComponent<PlayerStealth>();
        SetRef(stealth, "tuning", playerTuning);
        player.transform.rotation = Quaternion.LookRotation(Flat(DoorLook - player.transform.position));
        var playerCam = cam.GetComponent<PlayerCamera>();

        // No StealthDirector: full awareness is not death here (contact is; the ChaseDirector checks it).
        // Adrian's wind.
        player.gameObject.AddComponent<PlayerStamina>();

        // ---- the hunters
        var huntersRoot = Child(chase, "Hunters");
        // Four of them. The fourth is the one carrying the laptop out of No. 14 until he is needed ahead (2:00).
        var brains = new HunterBrain[4];
        for (int i = 0; i < 4; i++)
            brains[i] = MakeHunter(huntersRoot, i, i < 3 ? IntroHunterSpots[i] : new Vector3(4.4f, 0.1f, 66f), hunterTuning, sounds);
        brains[3].gameObject.SetActive(false);
        BuildExtraHidingPlaces();

        var squad = chase.gameObject.AddComponent<HunterSquad>();
        var sq = new SerializedObject(squad);
        SetArray(sq.FindProperty("hunters"), brains);
        sq.FindProperty("tuning").objectReferenceValue = hunterTuning;
        sq.FindProperty("torchTuning").objectReferenceValue = torchTuning;
        var rp = sq.FindProperty("route");
        rp.arraySize = RouteLine.Length;
        for (int i = 0; i < RouteLine.Length; i++) rp.GetArrayElementAtIndex(i).vector3Value = RouteLine[i];
        sq.ApplyModifiedPropertiesWithoutUndo();

        // ---- the people and things around them
        var actors = Child(chase, "Actors");
        var laptop = BuildLaptopCarrier(actors);
        var carA = BuildDarkCar(actors, "DarkCar_HighStreet", new Vector3(-100.5f, 0, 104f), 270f, sounds,
            new Vector3(-115f, 0, 104f), new Vector3(-140f, 0, 104f));
        var carB = BuildDarkCar(actors, "DarkCar_BridgeLane", new Vector3(-66f, 0, 264f), 319f, sounds,
            new Vector3(-80f, 0, 280f), new Vector3(-104f, 0, 300f));
        BuildLane();
        BuildDog(actors, sounds);

        // ---- the three sightings (silent flags)
        var sightings = Child(chase, "Sightings");
        Sighting(sightings, "LaptopTaken", "saw_laptop_taken", new[] { new Bounds(new Vector3(-26.75f, 1.2f, 55.0f), new Vector3(3.2f, 2.4f, 2.8f)) },
            new[] { laptop.transform }, false, Vector3.zero, laptop, 40f, 9f, 0.8f);
        // No radio: a close, held look at one of them, at the chest where an officer's handset is always clipped.
        // Where they come closest: the back gardens, and the scaffold boards with one climbing after him.
        Sighting(sightings, "NoRadio", "saw_no_radio",
            new[] { new Bounds(new Vector3(-55.25f, 1.5f, 56f), new Vector3(8f, 3f, 12f)), new Bounds(new Vector3(-83.2f, 7f, 117f), new Vector3(2f, 2.6f, 20f)) },
            new Transform[0], true, new Vector3(0, 1.35f, 0), null, 8f, 15f, 1.0f);
        Sighting(sightings, "CarPlate", "saw_car_plate",
            new[] { new Bounds(new Vector3(-88.75f, 2f, 97f), new Vector3(13.5f, 5f, 84f)), new Bounds(new Vector3(-58.5f, 6.6f, 240f), new Vector3(3f, 2.4f, 30f)) },
            new[] { carA.Find("Plate"), carB.Find("Plate") }, false, Vector3.zero, null, 20f, 14f, 0.6f);

        // ---- sound, on the listener
        var audio = BuildChaseAudio(cam, player, sounds);

        // ---- the end
        var arrival = BuildArrivalLights(chase);
        var (rig, rigLight) = BuildArrestRig(chase);

        // ---- the director
        // The way back to the title screen in the standalone player (after the ending, or Esc twice).
        chase.gameObject.AddComponent<ChaseExit>();

        var director = chase.gameObject.AddComponent<ChaseDirector>();
        var so = new SerializedObject(director);
        so.FindProperty("player").objectReferenceValue = player;
        so.FindProperty("playerCamera").objectReferenceValue = playerCam;
        so.FindProperty("squad").objectReferenceValue = squad;
        so.FindProperty("chaseAudio").objectReferenceValue = audio;
        so.FindProperty("introLookAtPoint").vector3Value = DoorLook;
        var ih = so.FindProperty("introHunterSpots");
        ih.arraySize = 3;
        for (int i = 0; i < 3; i++) ih.GetArrayElementAtIndex(i).vector3Value = IntroHunterSpots[i];
        var cps = so.FindProperty("checkpoints");
        cps.arraySize = 4;
        SetCheckpoint(cps.GetArrayElementAtIndex(0), "Start", new Bounds(StartPos, Vector3.one), StartPos, 0f, IntroHunterSpots);
        SetCheckpoint(cps.GetArrayElementAtIndex(1), "Gate", new Bounds(new Vector3(-39.25f, 1f, 56f), new Vector3(7.5f, 3f, 11.6f)),
            new Vector3(-36.7f, 0.06f, 56.2f), 270f, new[] { new Vector3(-1.6f, 0f, 66f), new Vector3(2.4f, 0f, 68.8f), new Vector3(-1.6f, 0f, 71f) });
        SetCheckpoint(cps.GetArrayElementAtIndex(2), "HighStreet", new Bounds(new Vector3(-84.3f, 1f, 56.3f), new Vector3(3.6f, 3f, 3f)),
            new Vector3(-83.6f, 0.12f, 57.6f), 0f, new[] { new Vector3(-45f, 0.04f, 52.5f), new Vector3(-55f, 0.04f, 57f), new Vector3(-40f, 0.04f, 55f), new Vector3(-88.75f, 0f, 120f) });   // clear of the trampoline
        SetCheckpoint(cps.GetArrayElementAtIndex(3), "Underpass", new Bounds(new Vector3(-58.5f, -2f, 164.5f), new Vector3(3.5f, 2.5f, 4f)),
            new Vector3(-58.5f, -2.98f, 164.5f), 0f, new[] { new Vector3(-60f, 0f, 138f), new Vector3(-88.75f, 0f, 118f), new Vector3(-75f, 3.63f, 136f), new Vector3(-58.5f, 0.05f, 216f) });
        so.FindProperty("highStreetFarSide").boundsValue = new Bounds(new Vector3(-93.8f, 1f, 97f), new Vector3(3.2f, 3f, 90f));
        so.FindProperty("underpass").boundsValue = new Bounds(new Vector3(-58.5f, -1.7f, 182f), new Vector3(3.5f, 2.6f, 40f));
        so.FindProperty("bridgeDeck").boundsValue = new Bounds(new Vector3(-58.5f, 6.5f, 240f), new Vector3(2.5f, 2f, 30f));
        so.FindProperty("trackside").boundsValue = new Bounds(new Vector3(-40f, 1f, 240f), new Vector3(44f, 2f, 28f));
        var zones = new List<StealthZone>();
        foreach (var z in zoneRoot.GetComponentsInChildren<StealthZone>())
            if (z.name.Contains("BinStore") || z.name.Contains("InsideSkip")) zones.Add(z);
        SetArray(so.FindProperty("binZones"), zones.ToArray());
        SetArray(so.FindProperty("bins"), binColliders.ToArray());
        so.FindProperty("binClip").objectReferenceValue = sounds.bin;
        so.FindProperty("arrivalLights").objectReferenceValue = arrival;
        so.FindProperty("arrestRig").objectReferenceValue = rig;
        so.FindProperty("arrestLight").objectReferenceValue = rigLight;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v : Vector3.forward; }

    static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- tuning (created once)

    static (StealthTuning hunter, StealthTuning torch, StealthTuning player) EnsureChaseTunings()
    {
        var hunter = EnsureTuning(ChaseDir + "/HunterTuning.asset", t =>
        {
            // Much faster than a prison guard where it counts (guard: 8 s at 10 m; hunter: about 2.5 s), lethal up close, a wider, longer cone, sharper ears.
            t.viewRange = 15f; t.viewAngle = 90f; t.verticalViewAngle = 55f;
            t.darkZoneRange = 2.2f;
            t.secondsToCatchClose = 1.4f; t.secondsToCatchAtMaxRange = 10f; t.closeDistance = 1.5f;
            t.decayPerSecond = 0.35f; t.searchDecayPerSecond = 0.15f; t.investigateThreshold = 0.35f;
            t.hearingSensitivity = 1.3f;
            t.alertEnabled = false;                // they don't call it in
            t.caughtFreezeSeconds = 1.0f;
            t.investigateWalkSpeed = 2.4f; t.searchWalkSpeed = 2.4f; t.alertWalkSpeed = 3f;
        });
        var torch = EnsureTuning(ChaseDir + "/HunterTuning_Torch.asset", t =>
        {
            EditorUtility.CopySerialized(hunter, t);
            t.name = "HunterTuning_Torch";
            // Torches: the dark only hides you up close, and the beam reaches further.
            t.darkZoneRange = 16f; t.viewRange = 20f;   // a torch shone into a hiding place: crouched, seen within 5.6 m (the back of the garage from its door)
        });
        var player = EnsureTuning(ChaseDir + "/ChasePlayerTuning.asset", t =>
        {
            var br = AssetDatabase.LoadAssetAtPath<StealthTuning>(BlackridgeTuning);
            if (br != null) EditorUtility.CopySerialized(br, t);
            t.name = "ChasePlayerTuning";
            // The dark between the lamps is the gameplay: unlit, he is hard to see; in a sodium pool, easy.
            t.standingProfile = 0.55f; t.crouchingProfile = 0.35f;
            t.inLightMultiplier = 2.2f; t.litThreshold = 3f;   // a lamp pool or a floodlight, not a lit window
            // Sprinting on wet tarmac carries.
            t.crouchNoiseRadius = 1f; t.walkNoiseRadius = 3f; t.runNoiseRadius = 9f; t.loudSurfaceMultiplier = 1.6f;
        });
        return (hunter, torch, player);
    }

    static StealthTuning EnsureTuning(string path, System.Action<StealthTuning> configure)
    {
        var t = AssetDatabase.LoadAssetAtPath<StealthTuning>(path);
        if (t != null) return t;
        t = ScriptableObject.CreateInstance<StealthTuning>();
        configure(t);
        AssetDatabase.CreateAsset(t, path);
        AssetDatabase.SaveAssets();
        return t;
    }

    // ---------------------------------------------------------------- hunters

    /// <summary>
    /// One of the four: a Blackridge guard character in dark clothes and gloves. Its GuardPerception is switched to the
    /// hunters' tuning; its PrisonCharacter is off (HunterBrain moves it on the NavMesh); a torch; a whistle; his own
    /// breathing, audible only within a few metres.
    /// </summary>
    static HunterBrain MakeHunter(Transform parent, int i, Vector3 pos, StealthTuning tuning, ChaseSoundSynth.Set sounds)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{GuardDir}/Guard_{i + 1:00}.prefab");
        if (prefab == null) throw new System.Exception($"[PrologueChase] Missing {GuardDir}/Guard_{i + 1:00}.prefab. Run Blackridge → Build Guard and Prisoner Prefabs.");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = $"Hunter_{i + 1}";
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Flat(DoorLook - pos)));

        SetRef(go.GetComponent<GuardPerception>(), "tuning", tuning);
        var body = go.GetComponent<PrisonCharacter>();
        body.enabled = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(body);

        var agent = go.AddComponent<NavMeshAgent>();
        agent.radius = 0.3f; agent.height = 1.8f; agent.baseOffset = 0f;
        agent.speed = 3f; agent.acceleration = 14f; agent.angularSpeed = 720f; agent.stoppingDistance = 0.35f;
        agent.autoBraking = true; agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        agent.avoidancePriority = 40 + i;

        var boots = go.AddComponent<AudioSource>();
        boots.playOnAwake = false; boots.spatialBlend = 1f; boots.rolloffMode = AudioRolloffMode.Linear;
        boots.minDistance = 2f; boots.maxDistance = 26f; boots.dopplerLevel = 0f;
        // Whistles carry; breathing does not (the close cue: breathing that is not his own).
        var whistle = go.AddComponent<AudioSource>();
        whistle.playOnAwake = false; whistle.spatialBlend = 1f; whistle.rolloffMode = AudioRolloffMode.Linear;
        whistle.minDistance = 4f; whistle.maxDistance = 70f; whistle.dopplerLevel = 0f; whistle.volume = 0.8f;
        var breath = go.AddComponent<AudioSource>();
        breath.clip = sounds.breathOther; breath.loop = true; breath.playOnAwake = true; breath.spatialBlend = 1f;
        breath.rolloffMode = AudioRolloffMode.Linear; breath.minDistance = 0.8f; breath.maxDistance = 6f; breath.volume = 0.9f; breath.dopplerLevel = 0f;

        var torchGo = new GameObject("Torch");
        torchGo.transform.SetParent(go.transform, false);
        torchGo.transform.localPosition = new Vector3(0.24f, 1.32f, 0.3f);
        var torch = torchGo.AddComponent<Light>();
        torch.type = LightType.Spot; torch.useColorTemperature = false; torch.color = new Color(0.93f, 0.96f, 1f);
        torch.intensity = 55f; torch.range = 22f; torch.spotAngle = 34f; torch.innerSpotAngle = 16f; torch.shadows = LightShadows.None;
        lightCount++;
        var lens = Glow(torchGo.transform, "Lens", mFloodLens, torchGo.transform.position + go.transform.forward * 0.08f, new Vector3(0.06f, 0.06f, 0.03f));
        lens.transform.SetParent(torchGo.transform, true);

        Dress(go);

        var brain = go.AddComponent<HunterBrain>();
        var so = new SerializedObject(brain);
        so.FindProperty("torch").objectReferenceValue = torch;
        so.FindProperty("torchLens").objectReferenceValue = lens;
        so.FindProperty("boots").objectReferenceValue = boots;
        SetArray(so.FindProperty("bootClips"), sounds.boots);
        so.FindProperty("whistle").objectReferenceValue = whistle;
        SetArray(so.FindProperty("whistleClips"), sounds.whistles);
        so.FindProperty("breath").objectReferenceValue = breath;
        so.ApplyModifiedPropertiesWithoutUndo();
        return brain;
    }

    /// <summary>
    /// Dark clothes head to foot, gloves, nothing identifying: every garment the character pack gives him is swapped
    /// for a near-black cloth, boots included, and dark gloves go on his hands.
    /// </summary>
    static void Dress(GameObject hunter)
    {
        var cloth = AssetDatabase.LoadAssetAtPath<Material>(ChaseDir + "/M_PC_DarkCloth.mat");
        if (cloth == null)
        {
            cloth = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_PC_DarkCloth" };
            cloth.SetColor("_BaseColor", new Color(0.035f, 0.038f, 0.045f));
            cloth.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(cloth, ChaseDir + "/M_PC_DarkCloth.mat");
        }
        foreach (var r in hunter.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string n = r.name;
            if (!(n.Contains("shirt") || n.Contains("pants") || n.Contains("shoe") || n.Contains("jacket") || n.Contains("hoodie"))) continue;
            var mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++) mats[m] = cloth;
            r.sharedMaterials = mats;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        var anim = hunter.GetComponent<Animator>();
        foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
        {
            var hand = anim.GetBoneTransform(bone);
            if (hand == null) continue;
            var glove = new GameObject("Glove");
            glove.transform.SetParent(hand, false);
            glove.transform.localPosition = Vector3.zero;
            var mb = new MB();
            mb.Box(Vector3.zero, new Vector3(0.11f, 0.11f, 0.11f));
            var mesh = mb.ToMesh("Glove", false);
            meshes.Add(mesh);
            glove.AddComponent<MeshFilter>().sharedMesh = mesh;
            glove.AddComponent<MeshRenderer>().sharedMaterial = mUniform;
        }
    }

    /// <summary>
    /// A few more dark places in the tight ground late in the run (the yard bins, behind the site cabin, behind a skip
    /// in the wasteground), and the ways in for them where a hiding place is enclosed: they duck under the garage door
    /// and climb into the skip, so neither is somewhere he can be seen but not reached.
    /// </summary>
    static void BuildExtraHidingPlaces()
    {
        HidingPlace("Yard_BehindBins", new Vector3(-62.6f, 0.9f, 126.45f), new Vector3(2.2f, 1.8f, 0.8f), 0.12f);
        HidingPlace("Wasteground_BehindCabin", new Vector3(-14.7f, 0.9f, 288.75f), new Vector3(1.3f, 1.8f, 3.6f), 0.1f);
        HidingPlace("Wasteground_BehindSkip", new Vector3(-37.4f, 0.9f, 260.7f), new Vector3(3.2f, 1.8f, 1.3f), 0.12f, 12f);

        var links = Child(root.Find("Chase"), "HunterLinks");
        void Link(string name, Vector3 a, Vector3 b, float width)
        {
            var go = new GameObject("Link_" + name);
            go.transform.SetParent(links, false);
            var l = go.AddComponent<NavMeshLink>();
            l.startPoint = a; l.endPoint = b; l.width = width; l.bidirectional = true; l.costModifier = 3f;
        }
        Link("GarageDoor_DuckUnder", new Vector3(-56.0f, 0.04f, 131.6f), new Vector3(-53.6f, 0.04f, 131.6f), 2.6f);
        Link("Skip_ClimbIn", new Vector3(-85.45f, 0.02f, 102.8f), new Vector3(-86.9f, 0.16f, 102.8f), 2.8f);
    }

    // ---------------------------------------------------------------- the laptop, the dark cars, the dog

    /// <summary>One of them carrying a laptop out of No. 14 to a dark car parked across the alley mouth. Returns the laptop.</summary>
    static GameObject BuildLaptopCarrier(Transform parent)
    {
        // The car, boot open towards the alley so the bin store looks straight down at it.
        var k = new Kit(Child(parent, "DarkCar_Laptop"));
        Car(k, new Vector3(2.3f, 0, 53.9f), 180f, mCarBlack);
        k[mCarBlack].Box(new Vector3(2.3f, 1.25f, 56.35f), new Vector3(1.6f, 0.05f, 0.9f), Quaternion.Euler(-55f, 0, 0));
        k.Flush();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{GuardDir}/Guard_04.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = "LaptopCarrier";
        Vector3[] pts = { new Vector3(6.3f, 0.1f, 71.4f), new Vector3(5.0f, 0.1f, 71.0f), new Vector3(4.4f, 0.1f, 58.4f), new Vector3(2.3f, 0.1f, 57.0f) };
        go.transform.SetPositionAndRotation(pts[0], Quaternion.LookRotation(Vector3.back));
        Object.DestroyImmediate(go.GetComponent<GuardPerception>());
        var pc = go.GetComponent<PrisonCharacter>();
        pc.Configure(PrisonCharacter.Role.Prisoner, PrisonCharacter.Routine.PingPong, pts, 1.6f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(pc);
        Dress(go);

        var laptop = new GameObject("Laptop");
        laptop.transform.SetParent(go.transform, false);
        laptop.transform.localPosition = new Vector3(0f, 1.08f, 0.3f);
        laptop.transform.localRotation = Quaternion.Euler(-12f, 0, 0);
        laptop.AddComponent<MeshFilter>().sharedMesh = BoxMesh(new Vector3(0.36f, 0.035f, 0.26f));
        laptop.AddComponent<MeshRenderer>().sharedMaterial = mSteel;
        var lc = go.AddComponent<LaptopCarrier>();
        var so = new SerializedObject(lc);
        so.FindProperty("laptop").objectReferenceValue = laptop;
        so.FindProperty("carPoint").vector3Value = pts[3];
        so.FindProperty("activeUntil").floatValue = 120f;   // then he is the fourth, appearing ahead of Adrian
        so.ApplyModifiedPropertiesWithoutUndo();
        return laptop;
    }

    /// <summary>
    /// The dark car: parked, engine off, a second figure already in the passenger seat, rear plate (part of it under
    /// road dirt) towards where Adrian will see it from. Built in its own space so it can drive off. Returns its root.
    /// </summary>
    static Transform BuildDarkCar(Transform parent, string name, Vector3 pos, float yaw, ChaseSoundSynth.Set sounds, params Vector3[] path)
    {
        var car = Child(parent, name);
        var k = new Kit(car);
        // Local space: front +Z.
        RB(k.Visual(mCarBlack), Vector3.zero, 0, new Vector3(0, 0.63f, 0), new Vector3(1.76f, 0.62f, 4.2f));
        RB(k.Visual(mGlassDark), Vector3.zero, 0, new Vector3(0, 1.17f, -0.15f), new Vector3(1.6f, 0.48f, 2.2f));
        RB(k.Visual(mCarBlack), Vector3.zero, 0, new Vector3(0, 1.43f, -0.2f), new Vector3(1.5f, 0.06f, 1.8f));
        foreach (float sx in new[] { -0.8f, 0.8f })
            foreach (float sz in new[] { -1.35f, 1.35f })
                k.Visual(mTyre).Cyl(new Vector3(sx - 0.11f, 0.32f, sz), new Vector3(sx + 0.11f, 0.32f, sz), 0.32f, 10);
        // The passenger, already in his seat (near side), and the driver.
        foreach (float sx in new[] { 0.42f, -0.42f })
        {
            k.Visual(mUniform).Box(new Vector3(sx, 1.08f, 0.15f), new Vector3(0.42f, 0.5f, 0.3f));
            k.Visual(mUniform).Sphere(new Vector3(sx, 1.42f, 0.2f), 0.12f, 8);
        }
        // Rear lights, dark; the plate.
        foreach (float sx in new[] { -0.7f, 0.7f }) k.Visual(mFascia).Box(new Vector3(sx, 0.85f, -2.11f), new Vector3(0.3f, 0.1f, 0.02f));
        k.Visual(mPoliceYellow).Box(new Vector3(0, 0.55f, -2.115f), new Vector3(0.52f, 0.11f, 0.02f));
        k.Visual(mMud).Box(new Vector3(0.16f, 0.55f, -2.13f), new Vector3(0.2f, 0.1f, 0.01f));
        k.Flush();
        var plate = new GameObject("Plate").transform;
        plate.SetParent(car, false);
        plate.localPosition = new Vector3(0, 0.55f, -2.13f);
        Text(plate, "LV67 XRK", new Vector3(0, 0.55f, -2.126f), Vector3.back, 0.075f, new Color(0.03f, 0.03f, 0.03f));

        var engine = car.gameObject.AddComponent<AudioSource>();
        engine.clip = sounds.engine; engine.loop = true; engine.playOnAwake = false;
        engine.spatialBlend = 1f; engine.rolloffMode = AudioRolloffMode.Linear; engine.minDistance = 3f; engine.maxDistance = 45f; engine.volume = 0.7f;
        var ev = car.gameObject.AddComponent<DarkCarEvent>();
        var so = new SerializedObject(ev);
        var pp = so.FindProperty("path");
        pp.arraySize = path.Length;
        for (int i = 0; i < path.Length; i++) pp.GetArrayElementAtIndex(i).vector3Value = path[i];
        so.FindProperty("engine").objectReferenceValue = engine;
        so.ApplyModifiedPropertiesWithoutUndo();
        car.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        return car;
    }

    /// <summary>A lane past the wasteground, where the second dark car waits; seen from the bridge.</summary>
    static void BuildLane()
    {
        var k = new Kit(Child(root.Find("09_Wasteground"), "Lane"));
        BB(k[mTarmac], -112f, -0.1f, 258f, -46f, 0f, 268f);
        BB(k[mTarmac], -84f, -0.1f, 268f, -74f, 0f, 302f);
        k.Flush();
    }

    static void BuildDog(Transform parent, ChaseSoundSynth.Set sounds)
    {
        var go = new GameObject("Dog_Garden4");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(-61.5f, 0.45f, 60.85f);
        var src = go.AddComponent<AudioSource>();
        src.clip = sounds.dog; src.loop = true; src.playOnAwake = false; src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 3f; src.maxDistance = 55f; src.volume = 1f;
        go.AddComponent<DogBark>();
    }

    static void Sighting(Transform parent, string name, string flag, Bounds[] regions, Transform[] targets, bool hunters, Vector3 offset,
        GameObject requireActive, float maxDistance, float maxAngle, float dwell)
    {
        var w = new GameObject("Sighting_" + name).AddComponent<SightingWatcher>();
        w.transform.SetParent(parent, false);
        var so = new SerializedObject(w);
        so.FindProperty("flagId").stringValue = flag;
        var rp = so.FindProperty("regions");
        rp.arraySize = regions.Length;
        for (int i = 0; i < regions.Length; i++) rp.GetArrayElementAtIndex(i).boundsValue = regions[i];
        SetArray(so.FindProperty("targets"), targets);
        so.FindProperty("watchHunters").boolValue = hunters;
        so.FindProperty("targetOffset").vector3Value = offset;
        so.FindProperty("requireActive").objectReferenceValue = requireActive;
        so.FindProperty("maxDistance").floatValue = maxDistance;
        so.FindProperty("maxAngle").floatValue = maxAngle;
        so.FindProperty("dwellSeconds").floatValue = dwell;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetCheckpoint(SerializedProperty p, string name, Bounds area, Vector3 spawn, float yaw, Vector3[] hunters)
    {
        p.FindPropertyRelative("name").stringValue = name;
        p.FindPropertyRelative("area").boundsValue = area;
        p.FindPropertyRelative("spawn").vector3Value = spawn;
        p.FindPropertyRelative("yaw").floatValue = yaw;
        var hs = p.FindPropertyRelative("hunterSpawns");
        hs.arraySize = hunters.Length;
        for (int i = 0; i < hunters.Length; i++) hs.GetArrayElementAtIndex(i).vector3Value = hunters[i];
    }

    // ---------------------------------------------------------------- sound

    static ChaseAudio BuildChaseAudio(Camera cam, PlayerController player, ChaseSoundSynth.Set s)
    {
        var host = Child(cam.transform, "ChaseAudio");
        AudioSource Src(string n, AudioClip clip, bool loop, bool lowpass, bool play)
        {
            var go = new GameObject(n);
            go.transform.SetParent(host, false);
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.loop = loop; a.playOnAwake = play; a.spatialBlend = 0f;
            if (lowpass) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 22000f;
            return a;
        }
        var audio = host.gameObject.AddComponent<ChaseAudio>();
        var so = new SerializedObject(audio);
        so.FindProperty("player").objectReferenceValue = player;
        so.FindProperty("rainBed").objectReferenceValue = Src("RainBed", s.rainBed, true, true, true);
        so.FindProperty("rainSurfaceA").objectReferenceValue = Src("RainSurfaceA", s.rainTarmac, true, true, false);
        so.FindProperty("rainSurfaceB").objectReferenceValue = Src("RainSurfaceB", s.rainTarmac, true, true, false);
        so.FindProperty("breathCalm").objectReferenceValue = Src("BreathCalm", s.breathCalm, true, false, true);
        so.FindProperty("breathLaboured").objectReferenceValue = Src("BreathLaboured", s.breathLaboured, true, false, true);
        so.FindProperty("sirens").objectReferenceValue = Src("Sirens", s.siren, true, true, false);
        so.FindProperty("tarmacClip").objectReferenceValue = s.rainTarmac;
        so.FindProperty("softClip").objectReferenceValue = s.rainSoft;
        so.FindProperty("metalClip").objectReferenceValue = s.rainMetal;
        so.FindProperty("roofClip").objectReferenceValue = s.rainRoof;
        so.FindProperty("tunnelClip").objectReferenceValue = s.rainTunnel;
        so.ApplyModifiedPropertiesWithoutUndo();
        return audio;
    }

    // ---------------------------------------------------------------- 4:00

    /// <summary>The real police: blue light flooding in, placed ahead of wherever he is at 4:00. Off until then.</summary>
    static Transform BuildArrivalLights(Transform parent)
    {
        var g = Child(parent, "PoliceArrival");
        var lights = new List<Light>();
        var glows = new List<Renderer>();
        Vector3[] offs = { new Vector3(-2f, 0.6f, 0f), new Vector3(2f, 0.9f, 1.2f), new Vector3(0f, 1.4f, -1.5f), new Vector3(0.5f, 0.4f, 3f) };
        for (int i = 0; i < offs.Length; i++)
        {
            var l = MakeLight(g, "Blue_" + i, LightType.Point, offs[i], Quaternion.identity, PoliceBlue, 40f, 38f);
            l.transform.localPosition = offs[i];
            lights.Add(l);
            var r = Glow(g, "Lens_" + i, mBlueLens, offs[i], new Vector3(0.5f, 0.14f, 0.3f));
            r.transform.localPosition = offs[i];
            glows.Add(r);
        }
        var fl = g.gameObject.AddComponent<FlashingLights>();
        var so = new SerializedObject(fl);
        SetArray(so.FindProperty("groupA"), new Object[] { lights[0], lights[2] });
        SetArray(so.FindProperty("groupB"), new Object[] { lights[1], lights[3] });
        SetArray(so.FindProperty("glowA"), new Object[] { glows[0], glows[2] });
        SetArray(so.FindProperty("glowB"), new Object[] { glows[1], glows[3] });
        so.FindProperty("period").floatValue = 0.8f;
        so.ApplyModifiedPropertiesWithoutUndo();
        g.gameObject.SetActive(false);
        return g;
    }

    /// <summary>
    /// The arresting officer, kneeling beside Adrian with a hand on the back of his neck. Local space: +Z along his
    /// body (feet at 0, head at 1.65), +X the side his face is turned to; the officer kneels on the other side.
    /// And the blue light that pulses across his face. Both off until the end.
    /// </summary>
    static (Transform rig, Light light) BuildArrestRig(Transform parent)
    {
        var rig = Child(parent, "ArrestRig");
        var k = new Kit(rig);
        var u = k.Visual(mUniform);
        var v = k.Visual(mHiVis);
        u.Box(new Vector3(-0.62f, 0.12f, 0.75f), new Vector3(0.36f, 0.24f, 0.62f));      // shins on the ground
        u.Box(new Vector3(-0.62f, 0.42f, 1.0f), new Vector3(0.36f, 0.22f, 0.5f));        // thighs
        v.Box(new Vector3(-0.6f, 0.82f, 1.15f), new Vector3(0.46f, 0.58f, 0.3f));        // torso, leaning in
        u.Sphere(new Vector3(-0.56f, 1.24f, 1.25f), 0.12f, 8);                           // head
        u.Strut(new Vector3(-0.42f, 0.98f, 1.25f), new Vector3(-0.05f, 0.42f, 1.48f), 0.09f);   // arm to his neck
        u.Box(new Vector3(-0.02f, 0.38f, 1.5f), new Vector3(0.12f, 0.05f, 0.16f));       // the hand
        u.Strut(new Vector3(-0.78f, 0.98f, 1.2f), new Vector3(-0.5f, 0.45f, 0.85f), 0.09f);     // other hand on his back
        k.Flush();
        rig.gameObject.SetActive(false);

        var l = MakeLight(parent, "ArrestBlue", LightType.Point, Vector3.zero, Quaternion.identity, PoliceBlue, 9f, 10f);
        var fl = l.gameObject.AddComponent<FlashingLights>();
        var so = new SerializedObject(fl);
        SetArray(so.FindProperty("groupA"), new Object[] { l });
        so.FindProperty("period").floatValue = 1.1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        l.gameObject.SetActive(false);
        return (rig, l);
    }

    // ---------------------------------------------------------------- navigation

    /// <summary>
    /// The hunters' NavMesh, from physics colliders (the invisible stair ramps count; render-only details don't).
    /// Trigger volumes, invisible walls, the player and the hunters themselves are left out, so the hunters can walk
    /// where the player is kept out (they come from behind the police tape). Fences are crossed by NavMesh links.
    /// </summary>
    static void BakeNavMesh()
    {
        // The Humanoid agent type is the hunters (nothing else in the project uses the NavMesh): their size, not the
        // default 0.5 m radius, or the hoarding gap, the scaffold boards and the side passage close up.
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
        var agent = settings.FindProperty("m_Settings").GetArrayElementAtIndex(0);
        agent.FindPropertyRelative("agentRadius").floatValue = 0.3f;
        agent.FindPropertyRelative("agentHeight").floatValue = 1.7f;   // under the first scaffold lift, behind the hoarding
        agent.FindPropertyRelative("agentClimb").floatValue = 0.4f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        // Off-route ground is not walkable, so the hunters follow the corridor rather than cutting round the back of
        // the houses across open land.
        var ground = root.Find("Ground");
        if (ground != null)
        {
            var gm = ground.gameObject.AddComponent<NavMeshModifier>();
            gm.ignoreFromBuild = true;     // only the route's own surfaces are walkable
            gm.applyToChildren = true;
        }
        foreach (var t in new[] { zoneRoot, linkRoot, triggerRoot, boundsRoot, root.Find("Player"), root.Find("Chase") })
        {
            if (t == null) continue;
            var m = t.gameObject.AddComponent<NavMeshModifier>();
            m.ignoreFromBuild = true;
            m.applyToChildren = true;
        }
        var go = new GameObject("NavMesh");
        go.transform.SetParent(root, false);
        var s = go.AddComponent<NavMeshSurface>();
        s.collectObjects = CollectObjects.All;
        s.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        s.layerMask = ~0;
        s.overrideVoxelSize = true;
        s.voxelSize = 0.1f;
        s.buildHeightMesh = true;
        s.BuildNavMesh();
        string path = GenDir + "/Chase_NavMesh.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(s.navMeshData, path);
        s.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
    }
}
