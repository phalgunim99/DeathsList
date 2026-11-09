using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds LightingTest_CellBlock: a Victorian cell block hall plus service tunnel for atmosphere/lighting tests.
/// Everything (textures, materials, meshes, lights, probes, post) is generated, so re-running gives a clean rebuild.
/// Hall runs along +Z from z = 0 to 40, centred on x = 0. The service tunnel continues past the z = 40 end gate.
/// </summary>
public static class CellBlockBuilder
{
    const string Root = "Assets/LightingTest/CellBlock";
    const string TexDir = Root + "/Textures";
    const string MatDir = Root + "/Materials";
    const string GenDir = Root + "/Generated";
    const string ScenePath = "Assets/Scenes/LightingTest_CellBlock.unity";
    const string ShotDir = "Screenshots/LightingTest_CellBlock";

    // Hall
    const float HallLen = 40f, HalfW = 6f, Pitch = 3.4f, CellStart = 3f, LevelH = 3.6f, Spring = 7.2f, CrownY = 10f;
    const int CellsPerSide = 10;
    const float OuterRevealD = 0.35f, InnerFrameD = 0.25f;     // recessed arch, then the door frame
    const float DeckTop = 3.6f, GantryInner = 4.5f;            // gantry runs x = 4.5..6
    static readonly float[] SkylightZ = { 4f, 12f, 20f, 28f, 36f };
    const float SkyHoleR = 1.0f, CrownHalf = 1.28f, CrownBottom = 9.9f, CrownT = 0.5f;
    const float ShaftTiltDeg = 12f, LightAboveHole = 10f;
    static readonly float[] LampZ = { 3f, 9.8f, 16.6f, 23.4f, 30.2f, 37f };   // piers, ~6.8 m apart
    static readonly float[] RingZ = { 6.4f, 13.2f, 20f, 26.8f, 33.6f };

    // Tunnel
    const float TunStart = 40.6f, TunLen = 20f, TunHalfW = 1.5f, TunSpring = 2f, TunEnd = 68f;

    // Vault: segmental barrel springing at 7.2 m, crown at 10 m, spanning 12 m.
    static float VaultR => (HalfW * HalfW + (CrownY - Spring) * (CrownY - Spring)) / (2f * (CrownY - Spring));
    static float VaultCY => CrownY - VaultR;

    // Shaft cone: from the skylight hole down the tilted light axis to just below the floor.
    static float ShaftLength => (CrownBottom + 0.6f) / Mathf.Cos(ShaftTiltDeg * Mathf.Deg2Rad);
    static float ShaftBottomRadius => SkyHoleR * (LightAboveHole + ShaftLength) / LightAboveHole;

    static readonly List<Mesh> generatedMeshes = new List<Mesh>();

    static Material mFloorWet, mCellFloor, mBrick, mCellWall, mStone, mIron, mSteel, mPipe, mWood, mNet;
    static Material mSkyGlow, mBulbWarm, mBulbRed, mShaft, mShaftReflection, mDust, mHaze;

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Deaths List/Lighting Test/Build Cell Block Scene")]
    public static void Build() => Build(false);

    [MenuItem("Tools/Deaths List/Lighting Test/Build Cell Block Scene (regenerate textures)")]
    public static void BuildRegen() => Build(true);

    public static void Build(bool regenerateTextures)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isDirty && s.path != ScenePath)
            {
                Debug.LogError($"[CellBlock] '{s.name}' has unsaved changes. Save it first; the builder opens a new scene.");
                return;
            }
        }

        foreach (var d in new[] { TexDir, MatDir, GenDir, Root + "/Shaders" }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();

        GenerateTextures(regenerateTextures);
        CreateMaterials();

        AssetDatabase.DeleteAsset(GenDir + "/CellBlock_Meshes.asset");
        generatedMeshes.Clear();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupEnvironment();

        var root = new GameObject("LightingTest_CellBlock").transform;
        BuildHall(Child(root, "Hall"));
        BuildCells(Child(root, "Cells"));
        BuildGantries(Child(root, "Gantries"));
        BuildIronwork(Child(root, "Ironwork"));
        BuildTunnel(Child(root, "ServiceTunnel"));
        BuildSkylightLighting(Child(root, "Skylights"));
        BuildWallLamps(Child(root, "WallLamps"));
        BuildProbes(Child(root, "ReflectionProbes"));
        BuildCameraAndPost(root);

        SaveMeshes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        BakeProbes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[CellBlock] Built {ScenePath}: {generatedMeshes.Count} meshes, {Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length} lights.");
    }

    [MenuItem("Tools/Deaths List/Lighting Test/Rebake Cell Block Probes")]
    public static void BakeProbes()
    {
        SimulateParticles();
        foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
        {
            string path = $"{GenDir}/Probe_{p.name}.exr";
            p.mode = ReflectionProbeMode.Custom;
            if (!Lightmapping.BakeReflectionProbe(p, path)) { Debug.LogError($"[CellBlock] Probe bake failed: {p.name}"); continue; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            p.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            EditorUtility.SetDirty(p);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    [MenuItem("Tools/Deaths List/Lighting Test/Capture Cell Block Shots")]
    public static void CaptureShots()
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[CellBlock] No main camera. Build the scene first."); return; }
        Directory.CreateDirectory(ShotDir);
        SimulateParticles();

        const float eye = 1.7f;
        float cellZ = CellStart + Pitch * 5.5f;          // ground floor, right side, 6th cell
        float redZ = TunStart + TunLen * 2f / 3f;
        Shot(cam, "01_hall_length", new Vector3(-3f, eye, 0.7f), new Vector3(1f, 2.8f, HallLen));
        Shot(cam, "02_under_skylight", new Vector3(0.7f, eye, 21.6f), new Vector3(0f, CrownBottom, 20f));
        Shot(cam, "03_from_cell", new Vector3(7.5f, eye, cellZ + 0.3f), new Vector3(0f, 2.6f, cellZ - 1.2f));
        Shot(cam, "04_service_tunnel", new Vector3(0.35f, eye, TunStart + 0.9f), new Vector3(-0.15f, 1.75f, redZ + 8f));
        cam.transform.SetPositionAndRotation(new Vector3(0f, eye, 1.2f), Quaternion.LookRotation(Vector3.forward));
        Debug.Log($"[CellBlock] Shots saved to {Path.GetFullPath(ShotDir)}");
    }

    static void Shot(Camera cam, string name, Vector3 pos, Vector3 target)
    {
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos, Vector3.up));
        var rt = new RenderTexture(new RenderTextureDescriptor(1920, 1080, RenderTextureFormat.ARGB32, 24) { sRGB = true });
        var req = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
        else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes($"{ShotDir}/{name}.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    static void SimulateParticles()
    {
        foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            ps.Simulate(20f, true, true, false);
    }

    // ------------------------------------------------------------------ environment

    static void SetupEnvironment()
    {
        var ls = new LightingSettings { name = "CellBlock_Lighting", bakedGI = false, realtimeGI = false };
        AssetDatabase.DeleteAsset(GenDir + "/CellBlock_Lighting.lighting");
        AssetDatabase.CreateAsset(ls, GenDir + "/CellBlock_Lighting.lighting");
        Lightmapping.lightingSettings = ls;

        var black = new Cubemap(16, TextureFormat.RGBA32, false);
        foreach (CubemapFace f in System.Enum.GetValues(typeof(CubemapFace)))
        {
            if (f == CubemapFace.Unknown) continue;
            var px = new Color[16 * 16];
            black.SetPixels(px, f);
        }
        black.Apply();
        AssetDatabase.DeleteAsset(GenDir + "/BlackReflection.cubemap");
        AssetDatabase.CreateAsset(black, GenDir + "/BlackReflection.cubemap");

        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.004f, 0.005f, 0.007f);   // near zero: unlit areas fall to black
        RenderSettings.ambientIntensity = 0f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = black;
        RenderSettings.reflectionIntensity = 1f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.05f;
        RenderSettings.fogColor = new Color(0.008f, 0.011f, 0.016f);
        DynamicGI.UpdateEnvironment();
    }

    static void BuildCameraAndPost(Transform root)
    {
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.SetParent(root);
        camGo.transform.SetPositionAndRotation(new Vector3(0, 1.7f, 1.2f), Quaternion.identity);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 120f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = true;
        var cd = cam.GetUniversalAdditionalCameraData();
        cd.renderPostProcessing = true;
        cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cd.antialiasingQuality = AntialiasingQuality.High;

        string path = Root + "/CellBlock_Volume.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = Add<Bloom>(profile);
        bloom.threshold.value = 0.85f;
        bloom.intensity.value = 1.6f;
        bloom.scatter.value = 0.75f;
        bloom.tint.value = new Color(0.86f, 0.92f, 1f);
        bloom.highQualityFiltering.value = true;

        var vig = Add<Vignette>(profile);
        vig.color.value = Color.black;
        vig.intensity.value = 0.5f;
        vig.smoothness.value = 0.45f;
        vig.rounded.value = false;

        var tone = Add<Tonemapping>(profile);
        tone.mode.value = TonemappingMode.ACES;

        var ca = Add<ColorAdjustments>(profile);
        ca.postExposure.value = 0.6f;
        ca.contrast.value = 22f;
        ca.saturation.value = -28f;
        ca.colorFilter.value = new Color(0.95f, 0.97f, 1f);

        var wb = Add<WhiteBalance>(profile);
        wb.temperature.value = -8f;
        wb.tint.value = 0f;

        var smh = Add<ShadowsMidtonesHighlights>(profile);
        smh.shadows.value = new Vector4(0.86f, 0.94f, 1.14f, -0.05f);
        smh.midtones.value = new Vector4(0.95f, 0.99f, 1.06f, 0f);
        smh.highlights.value = new Vector4(1f, 1f, 1f, 0f);

        var lgg = Add<LiftGammaGain>(profile);
        lgg.lift.value = new Vector4(0.96f, 0.99f, 1.06f, -0.03f);
        lgg.gamma.value = new Vector4(1f, 1f, 1f, 0f);
        lgg.gain.value = new Vector4(1f, 1f, 1f, 0f);

        var grain = Add<FilmGrain>(profile);
        grain.type.value = FilmGrainLookup.Medium4;
        grain.intensity.value = 0.45f;
        grain.response.value = 0.75f;

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volGo = new GameObject("PostProcessVolume");
        volGo.transform.SetParent(root);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = profile;
    }

    static T Add<T>(VolumeProfile p) where T : VolumeComponent
    {
        var c = p.Add<T>(true);
        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    // ------------------------------------------------------------------ hall

    static void BuildHall(Transform parent)
    {
        // Wet floor, split per skylight bay so each tile sits mostly in one reflection probe.
        for (int k = 0; k < 5; k++)
            Group(parent, $"Floor_{k}", mFloorWet, mb => mb.Box(new Vector3(0, -0.15f, 4f + 8f * k), new Vector3(2 * HalfW, 0.3f, 8f)));

        // Side walls: an arched recess panel then a door-frame panel per cell, both levels, both sides.
        var arch = ArchHole(1.4f, 2.3f, true);
        var door = ArchHole(1.0f, 2.2f, false);
        Group(parent, "Walls", mBrick, mb =>
        {
            foreach (int s in new[] { -1, 1 })
            {
                var rot = Quaternion.Euler(0, 90 * s, 0);
                for (int lvl = 0; lvl < 2; lvl++)
                    for (int i = 0; i < CellsPerSide; i++)
                    {
                        float zc = CellStart + Pitch * (i + 0.5f);
                        float y0 = lvl * LevelH;
                        mb.Xf = Matrix4x4.TRS(new Vector3(s * HalfW, y0, zc), rot, Vector3.one);
                        mb.PlateWithHole(new Rect(-Pitch / 2, 0, Pitch, LevelH), arch, new Vector2(0, 1.15f), OuterRevealD);
                        mb.Xf = Matrix4x4.TRS(new Vector3(s * (HalfW + OuterRevealD), y0, zc), rot, Vector3.one);
                        mb.PlateWithHole(new Rect(-Pitch / 2, 0, Pitch, LevelH), door, new Vector2(0, 1.1f), InnerFrameD);
                    }
                mb.Xf = Matrix4x4.identity;
                float wt = OuterRevealD + InnerFrameD;
                mb.Box(new Vector3(s * (HalfW + wt / 2), Spring / 2, CellStart / 2), new Vector3(wt, Spring, CellStart));
                mb.Box(new Vector3(s * (HalfW + wt / 2), Spring / 2, HallLen - CellStart / 2), new Vector3(wt, Spring, CellStart));
            }
        });

        // Barrel vault: two curved side shells, a flat crown band broken by five skylight plates.
        float phiCrown = Mathf.Asin(CrownHalf / VaultR) * Mathf.Rad2Deg;
        float phiMax = Mathf.Asin(HalfW / VaultR) * Mathf.Rad2Deg;
        Group(parent, "Vault", mStone, mb =>
        {
            mb.Shell(VaultCY, VaultR, CrownT, phiCrown - 0.6f, phiMax, 0, HallLen, 24);
            mb.Shell(VaultCY, VaultR, CrownT, -phiMax, -phiCrown + 0.6f, 0, HallLen, 24);
            float prev = 0;
            foreach (float z in SkylightZ)
            {
                float a = z - CrownHalf, b = z + CrownHalf;
                if (a > prev) mb.Box(new Vector3(0, CrownBottom + CrownT / 2, (prev + a) / 2), new Vector3(2 * CrownHalf, CrownT, a - prev));
                mb.Xf = Matrix4x4.TRS(new Vector3(0, CrownBottom, z), Quaternion.Euler(-90, 0, 0), Vector3.one);
                mb.PlateWithHole(new Rect(-CrownHalf, -CrownHalf, 2 * CrownHalf, 2 * CrownHalf), Circle(SkyHoleR, 48), Vector2.zero, CrownT);
                mb.Xf = Matrix4x4.identity;
                prev = b;
            }
            mb.Box(new Vector3(0, CrownBottom + CrownT / 2, (prev + HallLen) / 2), new Vector3(2 * CrownHalf, CrownT, HallLen - prev));
        });

        // End walls: large arched gate opening at z = 0, tunnel-profile opening at z = 40.
        Group(parent, "EndWalls", mStone, mb =>
        {
            mb.Xf = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 180, 0), Vector3.one);
            mb.PlateWithHole(new Rect(-7.2f, 0, 14.4f, 10.8f), ArchHole(4f, 3f, true), new Vector2(0, 1.5f), 0.6f);
            mb.Xf = Matrix4x4.TRS(new Vector3(0, 0, HallLen), Quaternion.identity, Vector3.one);
            mb.PlateWithHole(new Rect(-7.2f, 0, 14.4f, 10.8f), ArchHole(2 * TunHalfW, TunSpring, true), new Vector2(0, 1f), TunStart - HallLen);
            mb.Xf = Matrix4x4.identity;
        });

        // Dark vestibule behind the z = 0 gate so nothing outside is open void.
        Group(parent, "Vestibule", mStone, mb =>
        {
            mb.Box(new Vector3(0, 3.2f, -4.1f) + Vector3.right * -4.3f, new Vector3(0.6f, 6.4f, 7.0f));
            mb.Box(new Vector3(0, 3.2f, -4.1f) + Vector3.right * 4.3f, new Vector3(0.6f, 6.4f, 7.0f));
            mb.Box(new Vector3(0, 3.2f, -7.9f), new Vector3(9.2f, 6.4f, 0.6f));
            mb.Box(new Vector3(0, 6.6f, -4.1f), new Vector3(9.2f, 0.4f, 7.0f));
        });
        Group(parent, "VestibuleFloor", mFloorWet, mb => mb.Box(new Vector3(0, -0.15f, -4.1f), new Vector3(8f, 0.3f, 7.0f)));
    }

    // ------------------------------------------------------------------ cells

    static void BuildCells(Transform parent)
    {
        float wt = OuterRevealD + InnerFrameD;
        float inner = HalfW + wt, depth = 3f, back = inner + depth;
        Group(parent, "CellWalls", mCellWall, mb =>
        {
            foreach (int s in new[] { -1, 1 })
            {
                mb.Box(new Vector3(s * (back + 0.3f), Spring / 2, HallLen / 2), new Vector3(0.6f, Spring, HallLen));
                for (int k = 0; k <= CellsPerSide; k++)
                    mb.Box(new Vector3(s * (inner + depth / 2), Spring / 2, CellStart + Pitch * k), new Vector3(depth, Spring, 0.3f));
                mb.Box(new Vector3(s * (inner + depth / 2 + 0.3f), Spring - 0.15f, HallLen / 2), new Vector3(depth + 0.6f, 0.3f, HallLen));
                // small high window recess in the back wall of each cell (unlit, just shape)
                for (int lvl = 0; lvl < 2; lvl++)
                    for (int i = 0; i < CellsPerSide; i++)
                        mb.Box(new Vector3(s * (back + 0.05f), lvl * LevelH + 2.6f, CellStart + Pitch * (i + 0.5f)), new Vector3(0.12f, 0.45f, 0.7f));
            }
        });
        Group(parent, "CellFloors", mCellFloor, mb =>
        {
            foreach (int s in new[] { -1, 1 })
            {
                mb.Box(new Vector3(s * (HalfW + (back + 0.6f - HalfW) / 2), -0.15f, HallLen / 2), new Vector3(back + 0.6f - HalfW, 0.3f, HallLen));
                mb.Box(new Vector3(s * (HalfW + (back - HalfW) / 2), LevelH - 0.15f, HallLen / 2), new Vector3(back - HalfW, 0.3f, HallLen));
            }
        });
        Group(parent, "Bunks", mWood, mb =>
        {
            foreach (int s in new[] { -1, 1 })
                for (int lvl = 0; lvl < 2; lvl++)
                    for (int i = 0; i < CellsPerSide; i++)
                    {
                        float y0 = lvl * LevelH;
                        float z = CellStart + Pitch * i + 0.15f + 0.42f;
                        float xc = s * (inner + 1.65f);
                        mb.Box(new Vector3(xc, y0 + 0.48f, z), new Vector3(2.0f, 0.06f, 0.75f));
                        foreach (float dx in new[] { -0.9f, 0.9f })
                            foreach (float dz in new[] { -0.32f, 0.32f })
                                mb.Box(new Vector3(xc + dx, y0 + 0.225f, z + dz), new Vector3(0.06f, 0.45f, 0.06f));
                    }
        });
    }

    // ------------------------------------------------------------------ gantries, stairs, netting

    static void BuildGantries(Transform parent)
    {
        const float riser = 0.18f, tread = 0.263f;
        const int steps = 20;
        float stairBottomZ = 3f + tread * (steps - 1);     // ~8.0
        Group(parent, "Steelwork", mSteel, mb =>
        {
            foreach (int s in new[] { -1, 1 })
            {
                float xd = s * (GantryInner + HalfW) / 2;
                mb.Box(new Vector3(xd, DeckTop - 0.075f, HallLen / 2), new Vector3(HalfW - GantryInner, 0.15f, HallLen));
                mb.Box(new Vector3(s * (GantryInner + 0.04f), DeckTop - 0.3f, HallLen / 2), new Vector3(0.08f, 0.3f, HallLen));
                for (int k = 0; k <= CellsPerSide; k++)
                {
                    float z = CellStart + Pitch * k;
                    mb.Strut(new Vector3(s * HalfW, 2.55f, z), new Vector3(s * (GantryInner + 0.1f), DeckTop - 0.2f, z), 0.08f);
                }

                // Railing on the inner edge, broken where the stair landings join.
                float xr = s * (GantryInner + 0.03f);
                var segs = new[] { (0f, 1.5f), (3f, 37f), (38.5f, HallLen) };
                foreach (var (a, b) in segs) Railing(mb, new Vector3(xr, DeckTop, a), new Vector3(xr, DeckTop, b));

                // Stairs at both ends, inboard of the gantry, rising toward the end walls.
                foreach (int e in new[] { 0, 1 })
                {
                    System.Func<float, float> Z = z => e == 0 ? z : HallLen - z;
                    float xs = s * (GantryInner - 0.75f);
                    mb.Box(new Vector3(xs, DeckTop - 0.075f, Z(2.25f)), new Vector3(1.5f, 0.15f, 1.5f));
                    for (int i = 1; i < steps; i++)
                    {
                        float zc = stairBottomZ - tread * (i - 0.5f);
                        mb.Box(new Vector3(xs, riser * i - 0.02f, Z(zc)), new Vector3(1.4f, 0.04f, tread + 0.01f));
                    }
                    var bottom = new Vector3(0, 0, Z(stairBottomZ + 0.1f));
                    var top = new Vector3(0, DeckTop, Z(3f));
                    foreach (float sx in new[] { GantryInner - 1.48f, GantryInner - 0.02f })
                    {
                        var off = new Vector3(s * sx, -0.12f, 0);
                        mb.Strut(bottom + off, top + off, 0.04f, 0.26f);
                    }
                    float xo = s * (GantryInner - 1.5f);
                    Railing(mb, new Vector3(xo, 0.05f, Z(stairBottomZ)), new Vector3(xo, DeckTop, Z(3f)));
                    Railing(mb, new Vector3(xo, DeckTop, Z(3f)), new Vector3(xo, DeckTop, Z(1.5f)));
                    Railing(mb, new Vector3(xo, DeckTop, Z(1.5f)), new Vector3(s * GantryInner, DeckTop, Z(1.5f)));
                }
            }
        });

        // Safety netting across the well between the walkways, sagging between edge cables.
        Group(parent, "SafetyNet", mNet, mb =>
        {
            mb.Net(-GantryInner, GantryInner, 8.3f, 31.7f, DeckTop - 0.12f, 0.45f);
            mb.Net(-2.9f, 2.9f, 0.5f, 8.3f, DeckTop - 0.12f, 0.35f);
            mb.Net(-2.9f, 2.9f, 31.7f, 39.5f, DeckTop - 0.12f, 0.35f);
        }, ShadowCastingMode.Off);   // 5 mm cords would not cast a readable shadow from a light 20 m up
        Group(parent, "NetCables", mIron, mb =>
        {
            float y = DeckTop - 0.12f;
            foreach (int s in new[] { -1, 1 })
            {
                mb.Cyl(new Vector3(s * GantryInner, y, 8.3f), new Vector3(s * GantryInner, y, 31.7f), 0.012f, 6);
                mb.Cyl(new Vector3(s * 2.9f, y, 0.5f), new Vector3(s * 2.9f, y, 8.3f), 0.012f, 6);
                mb.Cyl(new Vector3(s * 2.9f, y, 31.7f), new Vector3(s * 2.9f, y, 39.5f), 0.012f, 6);
            }
            foreach (float z in new[] { 0.5f, 8.3f, 31.7f, 39.5f })
                mb.Cyl(new Vector3(-GantryInner, y, z), new Vector3(GantryInner, y, z), 0.012f, 6);
        });
    }

    static void Railing(MB mb, Vector3 a, Vector3 b)
    {
        const float h = 1.05f;
        float len = Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z));
        int posts = Mathf.Max(1, Mathf.CeilToInt(len / 1.7f));
        for (int i = 0; i <= posts; i++)
        {
            var p = Vector3.Lerp(a, b, i / (float)posts);
            mb.Box(p + Vector3.up * h / 2, new Vector3(0.05f, h, 0.05f));
        }
        mb.Strut(a + Vector3.up * h, b + Vector3.up * h, 0.055f);
        mb.Strut(a + Vector3.up * (h * 0.5f), b + Vector3.up * (h * 0.5f), 0.03f);
        if (Mathf.Abs(a.y - b.y) < 0.01f) mb.Strut(a + Vector3.up * 0.05f, b + Vector3.up * 0.05f, 0.012f, 0.1f);
    }

    // ------------------------------------------------------------------ gates, skylight grids, chains, rings

    static void BuildIronwork(Transform parent)
    {
        Group(parent, "CellGates", mIron, mb =>
        {
            foreach (int s in new[] { -1, 1 })
                for (int lvl = 0; lvl < 2; lvl++)
                    for (int i = 0; i < CellsPerSide; i++)
                    {
                        float zc = CellStart + Pitch * (i + 0.5f);
                        mb.Xf = Matrix4x4.TRS(new Vector3(s * (HalfW + OuterRevealD + InnerFrameD / 2), lvl * LevelH, zc), Quaternion.Euler(0, 90 * s, 0), Vector3.one);
                        Gate(mb, 1.0f, 2.2f, false, 0.12f, 0.014f, new[] { 0.1f, 1.05f });
                        mb.Box(new Vector3(0.36f, 1.05f, -0.03f), new Vector3(0.16f, 0.22f, 0.07f));   // lock box
                    }
            mb.Xf = Matrix4x4.TRS(new Vector3(0, 0, -0.3f), Quaternion.Euler(0, 180, 0), Vector3.one);
            Gate(mb, 4f, 3f, true, 0.16f, 0.022f, new[] { 0.15f, 1.4f, 2.6f });
            mb.Xf = Matrix4x4.TRS(new Vector3(0, 0, HallLen + 0.3f), Quaternion.identity, Vector3.one);
            Gate(mb, 2 * TunHalfW, TunSpring, true, 0.15f, 0.02f, new[] { 0.15f, 1.2f });
            mb.Xf = Matrix4x4.identity;
        });

        Group(parent, "SkylightGrids", mIron, mb =>
        {
            foreach (float z in SkylightZ)
            {
                float y = CrownBottom + 0.06f;
                mb.Link(new Vector3(0, y, z), Quaternion.Euler(90, 0, 0), SkyHoleR - 0.03f, 0.035f, 0f, 48, 6);
                for (float o = -0.8f; o <= 0.81f; o += 0.4f)
                {
                    float half = Mathf.Sqrt(SkyHoleR * SkyHoleR - o * o);
                    mb.Box(new Vector3(o, y, z), new Vector3(0.045f, 0.07f, 2 * half));
                    mb.Box(new Vector3(0, y + 0.03f, z + o), new Vector3(2 * half, 0.05f, 0.04f));
                }
            }
        });

        Group(parent, "ChainsAndRings", mIron, mb =>
        {
            foreach (int s in new[] { -1, 1 })
                foreach (float z in RingZ)
                {
                    foreach (float y in new[] { 1.6f, LevelH + 1.5f })
                    {
                        float xw = s * HalfW;
                        mb.Box(new Vector3(xw - s * 0.01f, y, z), new Vector3(0.025f, 0.14f, 0.14f));
                        mb.Cyl(new Vector3(xw, y, z), new Vector3(xw - s * 0.07f, y, z), 0.016f, 8);
                        mb.Link(new Vector3(xw - s * 0.08f, y - 0.085f, z), Quaternion.identity, 0.075f, 0.014f, 0f, 20, 6);
                    }
                    // heavy chain from the ground ring down to the floor, trailing out
                    var top = new Vector3(s * (HalfW - 0.08f), 1.6f - 0.17f, z);
                    var path = new List<Vector3> { top, new Vector3(top.x, 0.04f, z), new Vector3(top.x - s * 0.5f, 0.04f, z + 0.25f), new Vector3(top.x - s * 0.8f, 0.04f, z - 0.05f) };
                    mb.Chain(path, 0.032f, 0.009f, 0.04f);
                }

            // Two long chains hanging from the vault crown to break up the shafts.
            mb.Chain(new List<Vector3> { new Vector3(0.7f, CrownBottom, 16f), new Vector3(0.7f, 4.6f, 16f) }, 0.05f, 0.014f, 0.06f);
            mb.Link(new Vector3(0.7f, 4.45f, 16f), Quaternion.identity, 0.12f, 0.02f, 0f, 20, 6);
            mb.Chain(new List<Vector3> { new Vector3(-0.6f, CrownBottom, 24f), new Vector3(-0.6f, 5.6f, 24f) }, 0.05f, 0.014f, 0.06f);
            mb.Link(new Vector3(-0.6f, 5.45f, 24f), Quaternion.identity, 0.12f, 0.02f, 0f, 20, 6);

            // Chain and padlock across the z = 0 gate.
            var sag = new List<Vector3>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f, x = Mathf.Lerp(-1.7f, 1.7f, t);
                sag.Add(new Vector3(x, 1.45f - 0.45f * (1 - (2 * t - 1) * (2 * t - 1)), -0.12f));
            }
            mb.Chain(sag, 0.035f, 0.01f, 0.045f);
            mb.Box(new Vector3(0, 0.95f, -0.12f), new Vector3(0.12f, 0.14f, 0.05f));
            mb.Link(new Vector3(0, 1.06f, -0.12f), Quaternion.identity, 0.04f, 0.01f, 0f, 12, 5);
        });
    }

    static void Gate(MB mb, float w, float s, bool arch, float spacing, float barR, float[] rails)
    {
        const float frame = 0.07f, depth = 0.05f;
        float r = w / 2;
        mb.Box(new Vector3(-r + frame / 2, s / 2, 0), new Vector3(frame, s, depth));
        mb.Box(new Vector3(r - frame / 2, s / 2, 0), new Vector3(frame, s, depth));
        foreach (float h in rails) mb.Box(new Vector3(0, h, 0), new Vector3(w, frame * 0.8f, depth * 0.7f));
        if (arch)
        {
            mb.Box(new Vector3(0, s, 0), new Vector3(w, frame * 0.8f, depth * 0.7f));
            const int n = 20;
            float ra = r - frame / 2;
            for (int k = 0; k < n; k++)
            {
                float a0 = Mathf.PI * k / n, a1 = Mathf.PI * (k + 1) / n;
                var p0 = new Vector3(Mathf.Cos(a0) * ra, s + Mathf.Sin(a0) * ra, 0);
                var p1 = new Vector3(Mathf.Cos(a1) * ra, s + Mathf.Sin(a1) * ra, 0);
                mb.Box((p0 + p1) / 2, new Vector3(frame, (p1 - p0).magnitude + 0.01f, depth), Quaternion.FromToRotation(Vector3.up, (p1 - p0).normalized));
            }
        }
        else mb.Box(new Vector3(0, s - frame / 2, 0), new Vector3(w, frame, depth));

        int bars = Mathf.FloorToInt((w - 2 * frame) / spacing);
        for (int k = 0; k < bars; k++)
        {
            float x = -(bars - 1) * spacing / 2 + k * spacing;
            float top = arch ? s + Mathf.Sqrt(Mathf.Max((r - frame) * (r - frame) - x * x, 0)) : s - frame;
            mb.Cyl(new Vector3(x, 0.02f, 0), new Vector3(x, top, 0), barR, 8, caps: false);
        }
    }

    // ------------------------------------------------------------------ service tunnel

    static void BuildTunnel(Transform parent)
    {
        float zMid = (TunStart + TunEnd) / 2, len = TunEnd - TunStart;
        Group(parent, "TunnelFloor", mFloorWet, mb =>
        {
            mb.Box(new Vector3(-0.85f, -0.15f, zMid), new Vector3(1.3f, 0.3f, len));
            mb.Box(new Vector3(0.85f, -0.15f, zMid), new Vector3(1.3f, 0.3f, len));
            mb.Box(new Vector3(0, -0.375f, zMid), new Vector3(0.4f, 0.15f, len));   // drain channel bed
        });
        Group(parent, "TunnelWalls", mBrick, mb =>
        {
            mb.Box(new Vector3(-TunHalfW - 0.2f, TunSpring / 2, zMid), new Vector3(0.4f, TunSpring, len));
            mb.Box(new Vector3(TunHalfW + 0.2f, TunSpring / 2, zMid), new Vector3(0.4f, TunSpring, len));
            mb.Shell(TunSpring, TunHalfW, 0.4f, -90f, 90f, TunStart, TunEnd, 24);
            mb.Box(new Vector3(0, 2f, TunEnd + 0.3f), new Vector3(2 * TunHalfW + 0.8f, 4f, 0.6f));
            // stone frame for the far gate
            mb.Xf = Matrix4x4.TRS(new Vector3(0, 0, TunStart + TunLen - 0.15f), Quaternion.identity, Vector3.one);
            mb.PlateWithHole(new Rect(-TunHalfW, 0, 2 * TunHalfW, TunSpring + TunHalfW + 0.05f), ArchHole(2.6f, TunSpring, true), new Vector2(0, 1f), 0.3f);
            mb.Xf = Matrix4x4.identity;
        });
        Group(parent, "TunnelIron", mIron, mb =>
        {
            float z0 = TunStart, z1 = TunStart + TunLen;
            mb.Box(new Vector3(-0.215f, -0.015f, (z0 + z1) / 2), new Vector3(0.03f, 0.03f, z1 - z0));
            mb.Box(new Vector3(0.215f, -0.015f, (z0 + z1) / 2), new Vector3(0.03f, 0.03f, z1 - z0));
            for (float z = z0 + 0.03f; z < z1; z += 0.06f)
                mb.Box(new Vector3(0, -0.0125f, z), new Vector3(0.4f, 0.025f, 0.018f));
            mb.Xf = Matrix4x4.TRS(new Vector3(0, 0, z1), Quaternion.identity, Vector3.one);
            Gate(mb, 2.6f, TunSpring, true, 0.14f, 0.018f, new[] { 0.15f, 1.1f });
            mb.Xf = Matrix4x4.identity;
        });
        Group(parent, "Pipes", mPipe, mb =>
        {
            float z0 = TunStart + 0.05f, z1 = TunStart + TunLen - 0.35f;
            var wallPipes = new[] { (-1.36f, 0.55f, 0.11f), (-1.4f, 0.93f, 0.075f), (-1.32f, 1.38f, 0.14f) };
            var ceilPipes = new[] { (-0.45f, 3.1f, 0.13f), (0.38f, 3.18f, 0.085f) };
            foreach (var (x, y, r) in wallPipes)
            {
                mb.Cyl(new Vector3(x, y, z0), new Vector3(x, y, z1), r, 16);
                for (float z = z0 + 1.5f; z < z1; z += 3f) mb.Cyl(new Vector3(x, y, z - 0.04f), new Vector3(x, y, z + 0.04f), r + 0.025f, 16);
                for (float z = z0 + 0.8f; z < z1; z += 2f) mb.Box(new Vector3((x - TunHalfW) / 2, y, z), new Vector3(Mathf.Abs(x + TunHalfW) + 0.02f, 0.04f, 0.06f));
            }
            foreach (var (x, y, r) in ceilPipes)
            {
                mb.Cyl(new Vector3(x, y, z0), new Vector3(x, y, z1), r, 16);
                for (float z = z0 + 1.5f; z < z1; z += 3f) mb.Cyl(new Vector3(x, y, z - 0.04f), new Vector3(x, y, z + 0.04f), r + 0.025f, 16);
                float ceil = TunSpring + Mathf.Sqrt(TunHalfW * TunHalfW - x * x);
                for (float z = z0 + 0.8f; z < z1; z += 2f) mb.Cyl(new Vector3(x, y, z), new Vector3(x, ceil + 0.05f, z), 0.012f, 6);
            }
        });

        float redZ = TunStart + TunLen * 2f / 3f;
        var red = CagedLamp(parent, "RedLamp", new Vector3(TunHalfW, 1.9f, redZ), -1, mBulbRed);
        var l = MakeLight(red, "RedLight", LightType.Point, Vector3.zero, Quaternion.identity, 16f, 12f);
        l.useColorTemperature = false;
        l.color = new Color(1f, 0.07f, 0.03f);
        l.shadows = LightShadows.Soft;
        l.shadowResolution = LightShadowResolution.Medium;

        // Glowing fog beyond the far gate (self-lit haze, no extra light source).
        var haze = new GameObject("FogBeyondGate");
        haze.transform.SetParent(parent);
        haze.transform.position = new Vector3(0, 1.6f, (TunStart + TunLen + TunEnd) / 2 + 0.3f);
        var ps = haze.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
        main.maxParticles = 60;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 2.5f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2.6f, 2.6f, 6f);
        FadeInOut(ps);
        var pr = haze.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mHaze; pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        pr.maxParticleSize = 2f;
    }

    // ------------------------------------------------------------------ skylights: spots, shafts, dust, sky glow

    static void BuildSkylightLighting(Transform parent)
    {
        float t = ShaftTiltDeg * Mathf.Deg2Rad;
        var dir = new Vector3(0, -Mathf.Cos(t), Mathf.Sin(t));
        float shaftLen = ShaftLength, rBot = ShaftBottomRadius;

        var cone = new MB();
        cone.Cone(SkyHoleR, rBot, shaftLen, 48);
        var coneMesh = cone.ToMesh("ShaftCone");
        generatedMeshes.Add(coneMesh);

        var sky = new MB();
        foreach (float z in SkylightZ)
            sky.Quad(new Vector3(-1.4f, 10.9f, z - 1.4f), new Vector3(1.4f, 10.9f, z - 1.4f), new Vector3(1.4f, 10.9f, z + 1.4f), new Vector3(-1.4f, 10.9f, z + 1.4f), Vector3.down,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        var skyGo = Group(parent, "SkyGlow", mSkyGlow, sky, ShadowCastingMode.Off);
        skyGo.GetComponent<MeshRenderer>().receiveShadows = false;

        for (int i = 0; i < SkylightZ.Length; i++)
        {
            var hole = new Vector3(0, CrownBottom, SkylightZ[i]);
            var spot = MakeLight(parent, $"SkylightSpot_{i}", LightType.Spot, hole - dir * LightAboveHole, Quaternion.LookRotation(dir, Vector3.forward), 3500f, 32f);
            spot.colorTemperature = 6500f;
            spot.color = new Color(0.76f, 0.86f, 1f);          // 6500K reads neutral; this filter makes it cool blue
            spot.spotAngle = 22f;
            spot.innerSpotAngle = 10f;
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 1f;
            spot.shadowNearPlane = 2f;
            spot.shadowResolution = LightShadowResolution.Medium;

            var shaft = new GameObject($"Shaft_{i}") { layer = 1 };
            shaft.transform.SetParent(parent);
            shaft.transform.SetPositionAndRotation(hole, Quaternion.FromToRotation(Vector3.down, dir));
            shaft.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var mr = shaft.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mShaft;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var refl = new GameObject($"ShaftReflection_{i}") { layer = 1 };
            refl.transform.SetParent(parent);
            refl.transform.position = new Vector3(hole.x, -hole.y, hole.z);
            refl.transform.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(dir.x, -dir.y, dir.z));
            refl.transform.localScale = new Vector3(1, -1, 1);
            refl.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var rr = refl.AddComponent<MeshRenderer>();
            rr.sharedMaterial = mShaftReflection;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.receiveShadows = false;
            rr.lightProbeUsage = LightProbeUsage.Off;
            rr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var dust = new GameObject("Dust") { layer = 1 };
            dust.transform.SetParent(shaft.transform, false);
            var ps = dust.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.0f, 0.02f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
            main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 30f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.ConeVolume;
            sh.angle = Mathf.Atan((rBot - SkyHoleR) / shaftLen) * Mathf.Rad2Deg;
            sh.radius = SkyHoleR * 0.95f;
            sh.length = shaftLen - 0.5f;
            sh.rotation = new Vector3(90, 0, 0);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.05f; noise.frequency = 0.35f; noise.scrollSpeed = 0.05f;
            FadeInOut(ps);
            var pr = dust.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mDust; pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        }
    }

    static void FadeInOut(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                  new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
        col.color = g;
    }

    // ------------------------------------------------------------------ wall lamps

    static void BuildWallLamps(Transform parent)
    {
        foreach (int s in new[] { -1, 1 })
            foreach (float z in LampZ)
            {
                var lamp = CagedLamp(parent, $"WallLamp_{(s < 0 ? "L" : "R")}_{z:0.0}", new Vector3(s * HalfW, 2.3f, z), -s, mBulbWarm);
                var l = MakeLight(lamp, "Light", LightType.Point, Vector3.zero, Quaternion.identity, 4f, 5.5f);
                l.colorTemperature = 2700f;
                l.shadows = LightShadows.None;
            }
    }

    /// <summary>A caged bulb on a wall bracket. wallPoint is on the wall face; outward is +1/-1 along X.</summary>
    static Transform CagedLamp(Transform parent, string name, Vector3 wallPoint, int outward, Material bulbMat)
    {
        var go = new GameObject(name).transform;
        go.SetParent(parent);
        go.position = wallPoint + Vector3.right * (outward * 0.2f);
        var cage = new MB();
        var o = Vector3.right * -outward;     // toward the wall, in local space
        cage.Box(o * 0.19f, new Vector3(0.03f, 0.3f, 0.2f));
        cage.Box(o * 0.13f + Vector3.up * 0.2f, new Vector3(0.12f, 0.03f, 0.03f));
        cage.Cyl(new Vector3(0, 0.18f, 0), new Vector3(0, 0.21f, 0), 0.1f, 16);
        cage.Cyl(new Vector3(0, -0.2f, 0), new Vector3(0, -0.17f, 0), 0.09f, 16);
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.PI / 3;
            var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.085f;
            cage.Cyl(p + Vector3.down * 0.18f, p + Vector3.up * 0.19f, 0.008f, 6);
        }
        Group(go, "Cage", mIron, cage);
        var bulb = new MB();
        bulb.Sphere(Vector3.zero, 0.05f, 12);
        var b = Group(go, "Bulb", bulbMat, bulb, ShadowCastingMode.Off);
        b.GetComponent<MeshRenderer>().receiveShadows = false;
        return go;
    }

    static Light MakeLight(Transform parent, string name, LightType type, Vector3 pos, Quaternion rot, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.rotation = rot;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        l.useColorTemperature = true;
        l.color = Color.white;
        l.intensity = intensity;
        l.range = range;
        return l;
    }

    // ------------------------------------------------------------------ probes

    static void BuildProbes(Transform parent)
    {
        for (int k = 0; k < 5; k++)
            Probe(parent, $"Hall_{k}", new Vector3(0, 1.7f, 4f + 8f * k), new Vector3(2 * HalfW, 10.4f, 8f), 3.5f);
        Probe(parent, "Tunnel_0", new Vector3(0, 1.5f, TunStart + 5f), new Vector3(2 * TunHalfW, 3.6f, 10f), 0.3f);
        Probe(parent, "Tunnel_1", new Vector3(0, 1.5f, TunStart + 15f), new Vector3(2 * TunHalfW, 3.6f, 10f), 0.3f);
    }

    static void Probe(Transform parent, string name, Vector3 capture, Vector3 size, float centreYOffset)
    {
        var go = new GameObject($"Probe_{name}");
        go.transform.SetParent(parent);
        go.transform.position = capture;
        var p = go.AddComponent<ReflectionProbe>();
        p.mode = ReflectionProbeMode.Custom;
        p.boxProjection = true;
        p.size = size;
        p.center = new Vector3(0, centreYOffset, 0);
        p.blendDistance = 1f;
        p.intensity = 2.5f;                  // exaggerated wet-floor reflections
        p.resolution = 256;
        p.hdr = true;
        p.nearClipPlane = 0.1f;
        p.farClipPlane = 80f;
        p.clearFlags = ReflectionProbeClearFlags.SolidColor;
        p.backgroundColor = Color.black;
    }

    // ------------------------------------------------------------------ scene helpers

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent);
        return t;
    }

    static GameObject Group(Transform parent, string name, Material mat, System.Action<MB> build, ShadowCastingMode shadows = ShadowCastingMode.TwoSided)
    {
        var mb = new MB();
        build(mb);
        return Group(parent, name, mat, mb, shadows);
    }

    static GameObject Group(Transform parent, string name, Material mat, MB mb, ShadowCastingMode shadows = ShadowCastingMode.TwoSided)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mesh = mb.ToMesh(parent.name + "_" + name);
        generatedMeshes.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
        return go;
    }

    static void SaveMeshes()
    {
        string path = GenDir + "/CellBlock_Meshes.asset";
        AssetDatabase.CreateAsset(generatedMeshes[0], path);
        for (int i = 1; i < generatedMeshes.Count; i++) AssetDatabase.AddObjectToAsset(generatedMeshes[i], path);
        AssetDatabase.SaveAssets();
    }

    static List<Vector2> ArchHole(float w, float spring, bool arch)
    {
        var pts = new List<Vector2> { new Vector2(-w / 2, 0), new Vector2(-w / 2, spring) };
        if (arch)
        {
            const int n = 24;
            for (int k = 1; k < n; k++)
            {
                float a = Mathf.PI * (1 - k / (float)n);
                pts.Add(new Vector2(Mathf.Cos(a) * w / 2, spring + Mathf.Sin(a) * w / 2));
            }
        }
        pts.Add(new Vector2(w / 2, spring));
        pts.Add(new Vector2(w / 2, 0));
        return pts;
    }

    static List<Vector2> Circle(float r, int n)
    {
        var pts = new List<Vector2>();
        for (int k = 0; k < n; k++) pts.Add(new Vector2(Mathf.Cos(2 * Mathf.PI * k / n), Mathf.Sin(2 * Mathf.PI * k / n)) * r);
        return pts;
    }

    // ------------------------------------------------------------------ materials

    static void CreateMaterials()
    {
        var brickA = Tex("Brick_Albedo"); var brickN = Tex("Brick_Height");
        var stoneA = Tex("Stone_Albedo"); var stoneN = Tex("Stone_Height");
        var floorA = Tex("Flags_Albedo"); var floorN = Tex("Flags_Height");
        var metalA = Tex("Metal_Albedo"); var metalN = Tex("Metal_Height");
        var netA = Tex("Net_Albedo");

        mFloorWet = Lit("M_FloorWet", new Color(1.6f, 1.6f, 1.65f), 0.88f, 0f, floorA, floorN, 0.6f, 2.4f);
        mCellFloor = Lit("M_CellFloor", new Color(1.25f, 1.25f, 1.25f), 0.5f, 0f, floorA, floorN, 0.8f, 2.4f);
        mBrick = Lit("M_Brick", Color.white, 1f, 0f, brickA, brickN, 1f, 2.04f);
        mCellWall = Lit("M_CellWall", new Color(0.85f, 0.88f, 0.92f), 0.7f, 0f, brickA, brickN, 1f, 2.04f);
        mStone = Lit("M_Stone", Color.white, 1f, 0f, stoneA, stoneN, 0.9f, 2.4f);
        mIron = Lit("M_Iron", Color.white, 0.9f, 0.8f, metalA, metalN, 0.5f, 1f);
        mSteel = Lit("M_Steel", new Color(1.15f, 1.15f, 1.15f), 0.85f, 0.7f, metalA, metalN, 0.5f, 1.3f);
        mPipe = Lit("M_Pipe", new Color(1.1f, 1.02f, 0.95f), 0.8f, 0.6f, metalA, metalN, 0.6f, 0.8f);
        mWood = Lit("M_Wood", new Color(0.1f, 0.075f, 0.055f), 0.22f, 0f, null, null, 0, 1f);

        // Alpha-blended, not alpha-tested: at a distance the 5 mm cords average out to a faint veil instead of
        // a solid-looking moire, and the net stays out of the depth texture so god rays pass through it.
        mNet = Lit("M_Net", Color.white, 0.25f, 0f, netA, null, 0, 0.1f, smoothFromAlpha: false, configure: m =>
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_BlendModePreserveSpecular", 0);
            m.SetFloat("_Cull", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
        });

        mSkyGlow = Unlit("M_SkyGlow", new Color(0.55f, 0.72f, 1f) * 5f);
        mBulbWarm = Unlit("M_BulbWarm", new Color(1f, 0.52f, 0.2f) * 12f);
        mBulbRed = Unlit("M_BulbRed", new Color(1f, 0.05f, 0.02f) * 14f);

        System.Action<Material> shaft = m =>
        {
            m.SetColor("_Color", new Color(0.62f, 0.72f, 0.92f));
            m.SetFloat("_Intensity", 0.6f);
            m.SetFloat("_RTop", SkyHoleR);
            m.SetFloat("_RBot", ShaftBottomRadius);
            m.SetFloat("_Length", ShaftLength);
        };
        mShaft = Custom("M_LightShaft", "DeathsList/LightShaft", shaft);
        mShaftReflection = Custom("M_LightShaftReflection", "DeathsList/LightShaft", m =>
        {
            shaft(m);
            m.SetFloat("_Mirror", 1);
            m.SetFloat("_FloorY", 0);
            m.SetFloat("_Reflectance", 3f);       // past physical (~0.85): concept-art wet floors read as near-mirrors
        });
        mDust = Custom("M_Dust", "DeathsList/SoftAdditive", m => m.SetColor("_Color", new Color(0.9f, 1.05f, 1.35f) * 0.45f));
        mHaze = Custom("M_Haze", "DeathsList/SoftAdditive", m =>
        {
            m.SetColor("_Color", new Color(0.03f, 0.04f, 0.055f));
            m.SetFloat("_Falloff", 1.5f);
            m.SetFloat("_DepthFade", 1.5f);
        });
        AssetDatabase.SaveAssets();
    }

    static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_{name}.png");

    static Material Save(Material m)
    {
        string path = $"{MatDir}/{m.name}.mat";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Lit(string name, Color tint, float smooth, float metal, Texture2D albedo, Texture2D normal, float normalScale, float tileMetres, bool smoothFromAlpha = true, System.Action<Material> configure = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", tint);
        m.SetColor("_Color", tint);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (albedo != null)
        {
            var scale = Vector2.one / tileMetres;
            m.SetTexture("_BaseMap", albedo);
            m.SetTexture("_MainTex", albedo);
            m.SetTextureScale("_BaseMap", scale);
            m.SetTextureScale("_MainTex", scale);
            if (smoothFromAlpha)
            {
                m.SetFloat("_SmoothnessTextureChannel", 1);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
        }
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", normalScale);
            m.EnableKeyword("_NORMALMAP");
        }
        configure?.Invoke(m);
        return Save(m);
    }

    static Material Unlit(string name, Color hdr)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        m.SetColor("_BaseColor", hdr);
        m.SetColor("_Color", hdr);
        return Save(m);
    }

    /// <summary>Configure before saving: creating the next asset reloads earlier ones from disk, dropping unsaved edits.</summary>
    static Material Custom(string name, string shader, System.Action<Material> configure)
    {
        var s = Shader.Find(shader);
        if (s == null) throw new System.Exception($"[CellBlock] Shader '{shader}' not found or failed to compile.");
        var m = new Material(s) { name = name };
        configure(m);
        return Save(m);
    }

    // ------------------------------------------------------------------ procedural textures

    static void GenerateTextures(bool force)
    {
        if (!force && Tex("Brick_Albedo") != null && Tex("Net_Albedo") != null) return;
        try
        {
            EditorUtility.DisplayProgressBar("Cell Block", "Brick", 0.1f);
            Masonry("Brick", 1024, 8, 24, 0.0024f, new Color(0.40f, 0.33f, 0.29f), new Color(0.30f, 0.30f, 0.29f), 0.22f, 0.05f, 0.16f, 0.55f, 0.1f, false, 11, 0.09f);
            EditorUtility.DisplayProgressBar("Cell Block", "Stone", 0.35f);
            Masonry("Stone", 1024, 4, 8, 0.0016f, new Color(0.40f, 0.40f, 0.39f), new Color(0.28f, 0.28f, 0.27f), 0.14f, 0.01f, 0.14f, 0.45f, 0.1f, false, 23, 0.06f);
            EditorUtility.DisplayProgressBar("Cell Block", "Flagstones", 0.6f);
            Masonry("Flags", 1024, 4, 4, 0.0022f, new Color(0.17f, 0.17f, 0.18f), new Color(0.09f, 0.09f, 0.09f), 0.3f, 0.01f, 0.9f, 0.96f, 0.72f, true, 37, 0.05f);
            EditorUtility.DisplayProgressBar("Cell Block", "Metal", 0.85f);
            Metal(512);
            Net(128);
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void Masonry(string name, int res, int cols, int rows, float joint, Color face, Color mortar, float toneVar, float warmVar,
        float smoothLo, float smoothHi, float jointSmooth, bool puddles, int seed, float heightScale)
    {
        var alb = new Color[res * res];
        var hgt = new Color[res * res];
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float u = (x + 0.5f) / res, v = (y + 0.5f) / res;
                float fy = v * rows; int row = (int)fy; float ly = fy - row;
                float fx = u * cols + ((row & 1) == 1 ? 0.5f : 0f); int col = Mathf.FloorToInt(fx); float lx = fx - col;
                int colW = ((col % cols) + cols) % cols;
                float edge = Mathf.Min(Mathf.Min(lx, 1 - lx) / cols, Mathf.Min(ly, 1 - ly) / rows);
                float bevel = Smooth(joint, joint * 2.4f, edge);

                float h1 = Hash(colW, row, seed), h2 = Hash(colW, row, seed + 7), h3 = Hash(colW, row, seed + 13);
                float fine = Fbm(u, v, 64, 3, seed + 1);
                float grime = Fbm(u, v, 4, 4, seed + 2);
                float streak = 0.65f * VNoise(u * 48, v * 3, 48, 3, seed + 3) + 0.35f * VNoise(u * 96, v * 6, 96, 6, seed + 4);
                float wet = Smooth(0.5f, 0.78f, streak * Mathf.Lerp(0.7f, 1.2f, grime));

                float tone = 1 + (h1 - 0.5f) * 2 * toneVar;
                var c = face * tone;
                c.r += (h2 - 0.5f) * warmVar; c.b -= (h2 - 0.5f) * warmVar * 0.5f;
                c *= Mathf.Lerp(0.82f, 1.1f, fine);
                c = Color.Lerp(mortar * (0.85f + 0.3f * fine), c, bevel);
                c *= Mathf.Lerp(0.5f, 1.1f, grime) * Mathf.Lerp(1f, 0.78f, wet);

                float sm = Mathf.Lerp(jointSmooth, Mathf.Lerp(smoothLo, smoothHi, wet), bevel);
                float ht = Mathf.Lerp(0.2f, 0.72f + 0.18f * fine + 0.1f * h3, bevel);

                if (puddles)
                {
                    float p = Smooth(0.54f, 0.6f, Fbm(u, v, 3, 4, seed + 5));
                    c *= Mathf.Lerp(1f, 0.65f, p);
                    sm = Mathf.Lerp(sm, 1f, p);
                    ht = Mathf.Lerp(ht, 0.7f, p);
                }
                int i = y * res + x;
                alb[i] = new Color(c.r, c.g, c.b, sm);
                hgt[i] = new Color(ht, ht, ht, 1);
            }
        WritePng($"T_{name}_Albedo", res, alb, false, 0);
        WritePng($"T_{name}_Height", res, hgt, true, heightScale);
    }

    static void Metal(int res)
    {
        var alb = new Color[res * res];
        var hgt = new Color[res * res];
        var iron = new Color(0.2f, 0.195f, 0.19f);
        var rust = new Color(0.32f, 0.19f, 0.12f);
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float u = (x + 0.5f) / res, v = (y + 0.5f) / res;
                float fine = Fbm(u, v, 32, 3, 91);
                float rm = Smooth(0.55f, 0.75f, Fbm(u, v, 6, 4, 92));
                var c = Color.Lerp(iron, rust, rm) * Mathf.Lerp(0.75f, 1.15f, fine);
                float sm = Mathf.Lerp(0.78f, 0.32f, rm) * Mathf.Lerp(0.85f, 1f, fine);
                float ht = 0.5f + 0.25f * fine + 0.25f * rm * fine;
                int i = y * res + x;
                alb[i] = new Color(c.r, c.g, c.b, sm);
                hgt[i] = new Color(ht, ht, ht, 1);
            }
        WritePng("T_Metal_Albedo", res, alb, false, 0);
        WritePng("T_Metal_Height", res, hgt, true, 0.02f);
    }

    static void Net(int res)
    {
        var px = new Color[res * res];
        int line = 3;
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                bool on = x < line || y < line;
                px[y * res + x] = new Color(0.16f, 0.16f, 0.15f, on ? 1 : 0);
            }
        WritePng("T_Net_Albedo", res, px, false, 0, cutout: false);
    }

    static void WritePng(string name, int res, Color[] px, bool heightToNormal, float heightScale, bool cutout = false)
    {
        string path = $"{TexDir}/{name}.png";
        var t = new Texture2D(res, res, TextureFormat.RGBA32, false);
        t.SetPixels(px);
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.anisoLevel = 8;
        imp.mipmapEnabled = true;
        if (heightToNormal)
        {
            imp.textureType = TextureImporterType.NormalMap;
            imp.convertToNormalmap = true;
            imp.heightmapScale = heightScale;
            imp.normalmapFilter = TextureImporterNormalFilter.Sobel;
        }
        else
        {
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = cutout;
            imp.mipMapsPreserveCoverage = cutout;
            imp.alphaTestReferenceValue = 0.5f;
        }
        imp.SaveAndReimport();
    }

    internal static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

    internal static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return h / (float)uint.MaxValue;
        }
    }

    /// <summary>Value noise that tiles with integer periods px, py.</summary>
    internal static float VNoise(float x, float y, int px, int py, int seed)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int x0 = ((ix % px) + px) % px, x1 = (x0 + 1) % px, y0 = ((iy % py) + py) % py, y1 = (y0 + 1) % py;
        float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    internal static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0, amp = 0.5f, norm = 0;
        for (int o = 0; o < octaves; o++)
        {
            int p = period << o;
            sum += amp * VNoise(u * p, v * p, p, p, seed + o * 17);
            norm += amp;
            amp *= 0.5f;
        }
        return sum / norm;
    }

    // ------------------------------------------------------------------ mesh builder

    internal class MB
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tri = new List<int>();
        public Matrix4x4 Xf = Matrix4x4.identity;
        public bool Empty => tri.Count == 0;

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 facing)
        {
            a = Xf.MultiplyPoint3x4(a); b = Xf.MultiplyPoint3x4(b); c = Xf.MultiplyPoint3x4(c);
            na = Xf.MultiplyVector(na).normalized; nb = Xf.MultiplyVector(nb).normalized; nc = Xf.MultiplyVector(nc).normalized;
            facing = Xf.MultiplyVector(facing);
            var cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(cr, facing) < 0) { (b, c) = (c, b); (nb, nc) = (nc, nb); (ub, uc) = (uc, ub); }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(na); n.Add(nb); n.Add(nc);
            uv.Add(ua); uv.Add(ub); uv.Add(uc);
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
        }

        public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nrm, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
        {
            Tri(p0, p1, p2, nrm, nrm, nrm, u0, u1, u2, nrm);
            Tri(p0, p2, p3, nrm, nrm, nrm, u0, u2, u3, nrm);
        }

        void QuadN(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
        {
            var f = n0 + n1 + n2 + n3;
            Tri(p0, p1, p2, n0, n1, n2, u0, u1, u2, f);
            Tri(p0, p2, p3, n0, n2, n3, u0, u2, u3, f);
        }

        /// <summary>Box with world-aligned planar UVs in metres, so neighbouring boxes tile continuously.</summary>
        public void Box(Vector3 c, Vector3 size, Quaternion? rotation = null)
        {
            var q = rotation ?? Quaternion.identity;
            var h = size * 0.5f;
            void Face(Vector3 nl, Vector3 vl)
            {
                var ul = Vector3.Cross(nl, vl);
                float hn = Mathf.Abs(Vector3.Dot(nl, h)), hu = Mathf.Abs(Vector3.Dot(ul, h)), hv = Mathf.Abs(Vector3.Dot(vl, h));
                var P = new Vector3[4];
                var U = new Vector2[4];
                var su = new[] { -1, -1, 1, 1 }; var sv = new[] { -1, 1, 1, -1 };
                var uw = q * ul; var vw = q * vl;
                for (int k = 0; k < 4; k++)
                {
                    P[k] = c + q * (nl * hn + ul * (su[k] * hu) + vl * (sv[k] * hv));
                    U[k] = new Vector2(Vector3.Dot(P[k], uw), Vector3.Dot(P[k], vw));
                }
                Quad(P[0], P[1], P[2], P[3], q * nl, U[0], U[1], U[2], U[3]);
            }
            Face(Vector3.right, Vector3.up); Face(Vector3.left, Vector3.up);
            Face(Vector3.forward, Vector3.up); Face(Vector3.back, Vector3.up);
            Face(Vector3.up, Vector3.forward); Face(Vector3.down, Vector3.back);
        }

        /// <summary>Box running from a to b (a beam, stringer or rail), cross-section w x h.</summary>
        public void Strut(Vector3 a, Vector3 b, float w, float h = -1)
        {
            if (h < 0) h = w;
            var d = b - a;
            var up = Mathf.Abs(Vector3.Dot(d.normalized, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            Box((a + b) / 2, new Vector3(w, h, d.magnitude), Quaternion.LookRotation(d, up));
        }

        public void Cyl(Vector3 a, Vector3 b, float r, int seg, bool caps = true)
        {
            var d = (b - a).normalized;
            float len = (b - a).magnitude;
            var p = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var q = Vector3.Cross(d, p);
            for (int k = 0; k < seg; k++)
            {
                float a0 = 2 * Mathf.PI * k / seg, a1 = 2 * Mathf.PI * (k + 1) / seg;
                var n0 = p * Mathf.Cos(a0) + q * Mathf.Sin(a0);
                var n1 = p * Mathf.Cos(a1) + q * Mathf.Sin(a1);
                QuadN(a + n0 * r, b + n0 * r, b + n1 * r, a + n1 * r, n0, n0, n1, n1,
                    new Vector2(a0 * r, 0), new Vector2(a0 * r, len), new Vector2(a1 * r, len), new Vector2(a1 * r, 0));
                if (caps)
                {
                    Tri(a, a + n0 * r, a + n1 * r, -d, -d, -d, Vector2.zero, Vector2.zero, Vector2.zero, -d);
                    Tri(b, b + n0 * r, b + n1 * r, d, d, d, Vector2.zero, Vector2.zero, Vector2.zero, d);
                }
            }
        }

        public void Sphere(Vector3 c, float r, int seg)
        {
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < seg * 2; j++)
                {
                    Vector3 S(int ii, int jj)
                    {
                        float th = Mathf.PI * ii / seg, ph = Mathf.PI * jj / seg;
                        return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    }
                    Vector3 a = S(i, j), b = S(i + 1, j), cc = S(i + 1, j + 1), d = S(i, j + 1);
                    QuadN(c + a * r, c + b * r, c + cc * r, c + d * r, a, b, cc, d, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                }
        }

        /// <summary>Chain link: a torus stretched into a stadium shape. Lies in local XY, long axis X.</summary>
        public void Link(Vector3 c, Quaternion q, float R, float r, float straight, int segA, int segB)
        {
            var path = new List<Vector3>();
            int half = Mathf.Max(2, segA / 2);
            for (int k = 0; k <= half; k++) { float a = -Mathf.PI / 2 + Mathf.PI * k / half; path.Add(new Vector3(Mathf.Cos(a) * R + straight / 2, Mathf.Sin(a) * R, 0)); }
            for (int k = 0; k <= half; k++) { float a = Mathf.PI / 2 + Mathf.PI * k / half; path.Add(new Vector3(Mathf.Cos(a) * R - straight / 2, Mathf.Sin(a) * R, 0)); }
            if (straight <= 0) { path.RemoveAt(path.Count - 1); path.RemoveAt(half + 1); }
            int m = path.Count;
            var rings = new Vector3[m, segB]; var norms = new Vector3[m, segB];
            for (int k = 0; k < m; k++)
            {
                var t = (path[(k + 1) % m] - path[(k - 1 + m) % m]).normalized;
                var outw = Vector3.Cross(t, Vector3.forward).normalized;
                if (Vector3.Dot(outw, path[k]) < 0) outw = -outw;
                for (int j = 0; j < segB; j++)
                {
                    float a = 2 * Mathf.PI * j / segB;
                    var dir = outw * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a);
                    rings[k, j] = c + q * (path[k] + dir * r);
                    norms[k, j] = q * dir;
                }
            }
            for (int k = 0; k < m; k++)
                for (int j = 0; j < segB; j++)
                {
                    int k1 = (k + 1) % m, j1 = (j + 1) % segB;
                    QuadN(rings[k, j], rings[k1, j], rings[k1, j1], rings[k, j1], norms[k, j], norms[k1, j], norms[k1, j1], norms[k, j1],
                        Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                }
        }

        /// <summary>Alternating links along a polyline.</summary>
        public void Chain(List<Vector3> path, float R, float r, float straight)
        {
            float pitch = 2 * R + straight - 2 * r;
            float total = 0;
            for (int i = 1; i < path.Count; i++) total += Vector3.Distance(path[i - 1], path[i]);
            int count = Mathf.Max(1, Mathf.FloorToInt(total / pitch));
            float walked = 0; int seg = 1, idx = 0;
            for (float s = pitch / 2; s < total; s += pitch, idx++)
            {
                while (seg < path.Count - 1 && walked + Vector3.Distance(path[seg - 1], path[seg]) < s) { walked += Vector3.Distance(path[seg - 1], path[seg]); seg++; }
                var a = path[seg - 1]; var b = path[seg];
                float t = (s - walked) / Mathf.Max(Vector3.Distance(a, b), 1e-4f);
                var p = Vector3.Lerp(a, b, t);
                var dir = (b - a).normalized;
                var q = Quaternion.AngleAxis(idx % 2 == 0 ? 0 : 90, dir) * Quaternion.FromToRotation(Vector3.right, dir);
                Link(p, q, R, r, straight, 8, 4);
            }
        }

        /// <summary>
        /// Flat slab (local XY, depth along +Z from 0 to D) with a convex hole, including the hole's reveal faces.
        /// Built by sweeping rays from 'centre' so each quad spans one hole edge and one outer edge.
        /// The hole may touch the outer edge (a door reaching the floor).
        /// </summary>
        public void PlateWithHole(Rect outer, List<Vector2> hole, Vector2 centre, float D)
        {
            var rect = new List<Vector2> { new Vector2(outer.xMin, outer.yMin), new Vector2(outer.xMax, outer.yMin), new Vector2(outer.xMax, outer.yMax), new Vector2(outer.xMin, outer.yMax) };
            var angles = new List<float>();
            foreach (var p in hole) angles.Add(Mathf.Atan2(p.y - centre.y, p.x - centre.x));
            foreach (var p in rect) angles.Add(Mathf.Atan2(p.y - centre.y, p.x - centre.x));
            for (int k = 0; k < 32; k++) angles.Add(-Mathf.PI + 2 * Mathf.PI * k / 32);
            angles.Sort();
            var A = new List<float>();
            foreach (var a in angles) if (A.Count == 0 || a - A[A.Count - 1] > 1e-6f) A.Add(a);

            int m = A.Count;
            var inn = new Vector2[m]; var outp = new Vector2[m];
            for (int k = 0; k < m; k++)
            {
                var d = new Vector2(Mathf.Cos(A[k]), Mathf.Sin(A[k]));
                inn[k] = RayHit(centre, d, hole);
                outp[k] = RayHit(centre, d, rect);
            }
            for (int k = 0; k < m; k++)
            {
                int j = (k + 1) % m;
                if ((inn[k] - outp[k]).sqrMagnitude < 1e-8f && (inn[j] - outp[j]).sqrMagnitude < 1e-8f) continue;
                Vector3 P(Vector2 p, float z) => new Vector3(p.x, p.y, z);
                Quad(P(inn[k], 0), P(outp[k], 0), P(outp[j], 0), P(inn[j], 0), Vector3.back, inn[k], outp[k], outp[j], inn[j]);
                Quad(P(inn[k], D), P(outp[k], D), P(outp[j], D), P(inn[j], D), Vector3.forward, inn[k], outp[k], outp[j], inn[j]);
            }
            float run = 0;
            for (int k = 0; k < hole.Count; k++)
            {
                var a = hole[k]; var b = hole[(k + 1) % hole.Count];
                float len = (b - a).magnitude;
                if (OnSameEdge(a, b, outer)) { run += len; continue; }
                var e = (b - a).normalized;
                var nrm = new Vector2(-e.y, e.x);
                if (Vector2.Dot(nrm, centre - a) < 0) nrm = -nrm;
                var n3 = new Vector3(nrm.x, nrm.y, 0);
                Quad(new Vector3(a.x, a.y, 0), new Vector3(b.x, b.y, 0), new Vector3(b.x, b.y, D), new Vector3(a.x, a.y, D), n3,
                    new Vector2(run, 0), new Vector2(run + len, 0), new Vector2(run + len, D), new Vector2(run, D));
                run += len;
            }
        }

        static bool OnSameEdge(Vector2 a, Vector2 b, Rect r)
        {
            const float e = 1e-4f;
            return (Mathf.Abs(a.y - r.yMin) < e && Mathf.Abs(b.y - r.yMin) < e) || (Mathf.Abs(a.y - r.yMax) < e && Mathf.Abs(b.y - r.yMax) < e)
                || (Mathf.Abs(a.x - r.xMin) < e && Mathf.Abs(b.x - r.xMin) < e) || (Mathf.Abs(a.x - r.xMax) < e && Mathf.Abs(b.x - r.xMax) < e);
        }

        static Vector2 RayHit(Vector2 o, Vector2 d, List<Vector2> poly)
        {
            float best = float.MaxValue;
            for (int k = 0; k < poly.Count; k++)
            {
                var p = poly[k]; var e = poly[(k + 1) % poly.Count] - p;
                float den = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(den) < 1e-9f) continue;
                var w = p - o;
                float t = (w.x * e.y - w.y * e.x) / den;
                float u = (w.x * d.y - w.y * d.x) / den;
                if (u >= -1e-5f && u <= 1 + 1e-5f && t > 1e-6f && t < best) best = t;
            }
            return best == float.MaxValue ? o : o + d * best;
        }

        /// <summary>Curved barrel shell about the Z axis. phi is measured from vertical (0 = crown).</summary>
        public void Shell(float cy, float R, float t, float phi0, float phi1, float z0, float z1, int seg)
        {
            Vector3 Pt(float phi, float rad, float z) { float a = phi * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * rad, cy + Mathf.Cos(a) * rad, z); }
            Vector3 Nr(float phi) { float a = phi * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0); }
            for (int k = 0; k < seg; k++)
            {
                float a = Mathf.Lerp(phi0, phi1, k / (float)seg), b = Mathf.Lerp(phi0, phi1, (k + 1) / (float)seg);
                float sa = a * Mathf.Deg2Rad * R, sb = b * Mathf.Deg2Rad * R;
                QuadN(Pt(a, R, z0), Pt(b, R, z0), Pt(b, R, z1), Pt(a, R, z1), -Nr(a), -Nr(b), -Nr(b), -Nr(a),
                    new Vector2(z0, sa), new Vector2(z0, sb), new Vector2(z1, sb), new Vector2(z1, sa));
                QuadN(Pt(a, R + t, z0), Pt(b, R + t, z0), Pt(b, R + t, z1), Pt(a, R + t, z1), Nr(a), Nr(b), Nr(b), Nr(a),
                    new Vector2(z0, sa), new Vector2(z0, sb), new Vector2(z1, sb), new Vector2(z1, sa));
                foreach (var (z, nz) in new[] { (z0, Vector3.back), (z1, Vector3.forward) })
                    Quad(Pt(a, R, z), Pt(b, R, z), Pt(b, R + t, z), Pt(a, R + t, z), nz, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            }
            foreach (var (phi, sgn) in new[] { (phi0, -1f), (phi1, 1f) })
            {
                float a = phi * Mathf.Deg2Rad;
                var tn = new Vector3(Mathf.Cos(a), -Mathf.Sin(a), 0) * sgn;
                Quad(Pt(phi, R, z0), Pt(phi, R + t, z0), Pt(phi, R + t, z1), Pt(phi, R, z1), tn, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        /// <summary>Sagging net between x0..x1, z0..z1, edges at height y, supported every bay along Z.</summary>
        public void Net(float x0, float x1, float z0, float z1, float y, float sag)
        {
            int nx = Mathf.CeilToInt((x1 - x0) / 0.25f), nz = Mathf.CeilToInt((z1 - z0) / 0.25f);
            Vector3 P(int i, int j)
            {
                float x = Mathf.Lerp(x0, x1, i / (float)nx), z = Mathf.Lerp(z0, z1, j / (float)nz);
                float u = (2 * (x - x0) / (x1 - x0)) - 1;
                float bay = Mathf.Sin(Mathf.PI * (z - z0) / 3.4f);
                return new Vector3(x, y - sag * (1 - u * u) - 0.08f * bay * bay * (1 - u * u * 0.5f), z);
            }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1);
                    Quad(a, b, c, d, Vector3.up, new Vector2(a.x, a.z) * 10, new Vector2(b.x, b.z) * 10, new Vector2(c.x, c.z) * 10, new Vector2(d.x, d.z) * 10);
                }
        }

        /// <summary>Shaft cone: top ring at y = 0, bottom at y = -L, capped both ends.</summary>
        public void Cone(float rTop, float rBot, float L, int seg)
        {
            for (int k = 0; k < seg; k++)
            {
                float a0 = 2 * Mathf.PI * k / seg, a1 = 2 * Mathf.PI * (k + 1) / seg;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Quad(d0 * rTop, d1 * rTop, d1 * rBot + Vector3.down * L, d0 * rBot + Vector3.down * L, (d0 + d1).normalized, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                Tri(Vector3.zero, d0 * rTop, d1 * rTop, Vector3.up, Vector3.up, Vector3.up, Vector2.zero, Vector2.zero, Vector2.zero, Vector3.up);
                var bc = Vector3.down * L;
                Tri(bc, bc + d0 * rBot, bc + d1 * rBot, Vector3.down, Vector3.down, Vector3.down, Vector2.zero, Vector2.zero, Vector2.zero, Vector3.down);
            }
        }

        /// <summary>Welds identical vertices (position, normal, UV) so the saved mesh asset stays small.</summary>
        public Mesh ToMesh(string name, bool tangents = true)
        {
            var map = new Dictionary<(int, int, int, int, int, int, int, int), int>();
            var wv = new List<Vector3>(); var wn = new List<Vector3>(); var wu = new List<Vector2>();
            var wt = new List<int>(tri.Count);
            foreach (int i in tri)
            {
                var p = v[i]; var q = n[i]; var t = uv[i];
                var key = (Mathf.RoundToInt(p.x * 1e4f), Mathf.RoundToInt(p.y * 1e4f), Mathf.RoundToInt(p.z * 1e4f),
                           Mathf.RoundToInt(q.x * 1e3f), Mathf.RoundToInt(q.y * 1e3f), Mathf.RoundToInt(q.z * 1e3f),
                           Mathf.RoundToInt(t.x * 1e4f), Mathf.RoundToInt(t.y * 1e4f));
                if (!map.TryGetValue(key, out int w)) { w = wv.Count; map[key] = w; wv.Add(p); wn.Add(q); wu.Add(t); }
                wt.Add(w);
            }
            var mesh = new Mesh { name = name, indexFormat = wv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(wv);
            mesh.SetNormals(wn);
            mesh.SetUVs(0, wu);
            mesh.SetTriangles(wt, 0);
            if (tangents) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
