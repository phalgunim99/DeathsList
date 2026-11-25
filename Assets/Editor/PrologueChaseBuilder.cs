using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using MB = CellBlockBuilder.MB;

/// <summary>
/// Builds Prologue_Chase: a British residential neighbourhood at night in heavy rain, laid out as one bending
/// corridor about 450 m long for a four-minute chase. Re-runnable: the scene, its meshes, materials, volume
/// profile and probe cubemaps are all regenerated each time. Never hand-edit the .unity file; change this.
///
/// Route (y = 0 is street level, metres):
///   1 Carden Road      x -3..3,   z -1 -> 63  (start z 10, police at z 63-80, alley mouth z 55-57 on the west)
///   2 Alley            z 55-57,   x -5 -> -35 (gate at x -35.25)
///   3 Back gardens     z 50-62,   x -35 -> -67 (fences at x -43.25, -51.25, -59.25, -67.25)
///   4 Side passage     z 55.5-57, x -67 -> -82
///   5 High street      x -95..-82, z 55 -> 139 (closed at z 139)
///   6 Scaffolding      east facade z 108-128, boards at y 6, drop onto the flat roof (y 3.6), down to the yard
///   7 Underpass        x -60..-57, z 152 -> 212, floor y -3
///   8 Footbridge       steps z 214-225, deck y 5.5 z 225-255, fence gap at z 240 down to the tracks
///   9 Wasteground      z 255-295, x -45..-5
/// Partial files: this one (kit, materials, lights, atmosphere, shots) and .Route (the segments).
/// </summary>
public static partial class PrologueChaseBuilder
{
    public const string ScenePath = "Assets/Scenes/Prologue_Chase.unity";
    const string Root = "Assets/PrologueChase";
    const string MatDir = Root + "/Materials";
    const string GenDir = Root + "/Generated";
    const string BRTex = "Assets/Blackridge/Textures";
    const string WorldTextMat = "Assets/Blackridge/Materials/M_BR_WorldText.mat";
    const string ShotDir = "Screenshots/Prologue_Chase";
    const int IgnoreRaycast = 2;
    const float Eye = 1.7f;

    static readonly Vector3 StartPos = new Vector3(-4.6f, 0.12f, 58.6f);

    static readonly List<Mesh> meshes = new List<Mesh>();
    static readonly Dictionary<string, Mesh> boxMeshes = new Dictionary<string, Mesh>();
    static Transform root, lightRoot, probeRoot, zoneRoot, boundsRoot, linkRoot, triggerRoot, stairRoot;
    static int lightCount, shadowCount, probeCount;
    static Font font;

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Blackridge/Prologue Chase/Build Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[PrologueChase] Exit Play mode first."); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isDirty && s.path != ScenePath)
            {
                Debug.LogError($"[PrologueChase] '{s.name}' has unsaved changes. Save it first; the builder opens a new scene.");
                return;
            }
        }
        foreach (var d in new[] { Root, MatDir, GenDir }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        CreateMaterials();

        AssetDatabase.DeleteAsset(GenDir + "/Chase_Meshes.asset");
        meshes.Clear(); boxMeshes.Clear();
        lightCount = shadowCount = probeCount = 0;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        root = new GameObject("Prologue_Chase").transform;
        lightRoot = Child(root, "Lighting");
        probeRoot = Child(root, "ReflectionProbes");
        zoneRoot = Child(root, "HidingPlaces");
        boundsRoot = Child(root, "InvisibleWalls");
        linkRoot = Child(root, "Traversal");
        triggerRoot = Child(root, "LightTriggers");
        stairRoot = Child(root, "StairRamps");
        binColliders.Clear();

        SetupEnvironment();
        var cam = BuildCamera();
        BuildGround(Child(root, "Ground"));
        BuildCardenRoad(Child(root, "01_CardenRoad"));
        BuildAlley(Child(root, "02_Alley"));
        BuildGardens(Child(root, "03_BackGardens"));
        BuildSidePassage(Child(root, "04_SidePassage"));
        BuildHighStreet(Child(root, "05_HighStreet"));
        BuildScaffolding(Child(root, "06_Scaffolding"));
        BuildUnderpass(Child(root, "07_Underpass"));
        BuildFootbridge(Child(root, "08_RailwayFootbridge"));
        BuildWasteground(Child(root, "09_Wasteground"));
        BuildProbes();
        var volume = BuildPost(cam);
        BuildRain(cam);
        BuildPlayer(volume);
        BuildChase(cam);

        BakeNavMesh();
        SaveMeshes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        BakeProbes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[PrologueChase] Built {ScenePath}: {meshes.Count} meshes, {lightCount} lights ({shadowCount} shadowed), " +
                  $"{probeCount} reflection probes, {zoneRoot.childCount} hiding places, {linkRoot.childCount} traversal links, " +
                  $"{boundsRoot.childCount} invisible walls.");
    }

    [MenuItem("Tools/Blackridge/Prologue Chase/Rebake Probes")]
    public static void BakeProbes()
    {
        foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
        {
            string path = $"{GenDir}/Probe_{p.name}.exr";
            if (!Lightmapping.BakeReflectionProbe(p, path)) { Debug.LogError($"[PrologueChase] Probe bake failed: {p.name}"); continue; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            p.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            EditorUtility.SetDirty(p);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    // ------------------------------------------------------------------ screenshots

    [MenuItem("Tools/Blackridge/Prologue Chase/Capture Shots")]
    public static void CaptureShots()
    {
        var cam = Camera.main;
        if (cam == null || SceneManager.GetActiveScene().path != ScenePath) { Debug.LogError("[PrologueChase] Open the built Prologue_Chase scene first."); return; }
        Directory.CreateDirectory(ShotDir);
        var player = Object.FindAnyObjectByType<PlayerController>();
        bool playerWasActive = player != null && player.gameObject.activeSelf;
        if (player != null) player.gameObject.SetActive(false);
        var oldPos = cam.transform.position; var oldRot = cam.transform.rotation;
        try
        {
            Shot(cam, "01_carden_road_start", new Vector3(StartPos.x, StartPos.y + Eye, StartPos.z), new Vector3(-0.5f, 2.2f, 72f));
            Shot(cam, "02_back_gardens", new Vector3(-36.6f, Eye, 56.4f), new Vector3(-66f, 1.6f, 55.2f));
            Shot(cam, "03_scaffold_boards", new Vector3(-83.2f, 6f + Eye, 109.6f), new Vector3(-83.6f, 6.3f, 128f));
            Shot(cam, "04_underpass", new Vector3(-59.3f, -3f + Eye, 171.5f), new Vector3(-58.2f, -2.0f, 202f));
        }
        finally
        {
            cam.transform.SetPositionAndRotation(oldPos, oldRot);
            if (player != null) player.gameObject.SetActive(playerWasActive);
        }
        Debug.Log($"[PrologueChase] Shots saved to {Path.GetFullPath(ShotDir)}");
    }

    static void Shot(Camera cam, string name, Vector3 pos, Vector3 target)
    {
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos, Vector3.up));
        // Rain only simulates in Play mode; fill the volume around this view for the still.
        var rain = Object.FindAnyObjectByType<RainFollow>();
        if (rain != null)
        {
            rain.transform.position = pos + Vector3.up * 9f + (target - pos).normalized * 6f;
            var ps = rain.GetComponent<ParticleSystem>();
            ps.Simulate(2f, true, true, false);
        }
        var rt = new RenderTexture(new RenderTextureDescriptor(1920, 1080, RenderTextureFormat.ARGB32, 24) { sRGB = true });
        // A plain camera render: a render request came out without the shadowed lamps.
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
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

    // ------------------------------------------------------------------ environment, camera, post, rain, player

    static readonly Color Night = new Color(0.004f, 0.0045f, 0.006f);

    static void SetupEnvironment()
    {
        var ls = new LightingSettings { name = "Chase_Lighting", bakedGI = false, realtimeGI = false };
        AssetDatabase.DeleteAsset(GenDir + "/Chase_Lighting.lighting");
        AssetDatabase.CreateAsset(ls, GenDir + "/Chase_Lighting.lighting");
        Lightmapping.lightingSettings = ls;

        // Nothing is lit that isn't lit by a source: no sky, no sun, ambient practically black.
        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.0025f, 0.0028f, 0.0036f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;
        RenderSettings.reflectionIntensity = 1f;
        // Rain-thickened air: exponential fog towards near-black, so lamps further down the road fade out.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.028f;
        RenderSettings.fogColor = new Color(0.016f, 0.017f, 0.021f);
        DynamicGI.UpdateEnvironment();
    }

    static Camera BuildCamera()
    {
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.SetParent(root);
        camGo.transform.SetPositionAndRotation(StartPos + new Vector3(0.6f, 1.6f, -3.4f), Quaternion.LookRotation(Vector3.forward));
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 260f;
        cam.allowHDR = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Night;
        var cd = cam.GetUniversalAdditionalCameraData();
        cd.renderPostProcessing = true;
        cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cd.antialiasingQuality = AntialiasingQuality.High;
        camGo.AddComponent<AudioListener>();
        return cam;
    }

    static Volume BuildPost(Camera cam)
    {
        string path = Root + "/Chase_Volume.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        var tone = Add<Tonemapping>(profile); tone.mode.value = TonemappingMode.ACES;
        var ca = Add<ColorAdjustments>(profile);
        ca.postExposure.value = 1.25f; ca.contrast.value = 18f; ca.saturation.value = -18f;
        ca.colorFilter.value = new Color(0.9f, 0.95f, 1f);
        var wb = Add<WhiteBalance>(profile); wb.temperature.value = -14f; wb.tint.value = 3f;
        var split = Add<SplitToning>(profile);
        split.shadows.value = new Color(0.32f, 0.42f, 0.55f); split.highlights.value = new Color(0.55f, 0.5f, 0.45f); split.balance.value = -25f;
        var bloom = Add<Bloom>(profile);
        bloom.threshold.value = 0.85f; bloom.intensity.value = 1.3f; bloom.scatter.value = 0.72f; bloom.highQualityFiltering.value = true;
        var vig = Add<Vignette>(profile); vig.intensity.value = 0.38f; vig.smoothness.value = 0.45f;
        var grain = Add<FilmGrain>(profile); grain.type.value = FilmGrainLookup.Medium3; grain.intensity.value = 0.45f; grain.response.value = 0.75f;
        var blur = Add<MotionBlur>(profile);
        blur.mode.value = MotionBlurMode.CameraOnly; blur.quality.value = MotionBlurQuality.Medium;
        blur.intensity.value = 0f; blur.clamp.value = 0.06f;
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var go = new GameObject("PostProcessVolume");
        go.transform.SetParent(root);
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = profile;
        go.AddComponent<SpeedMotionBlur>();
        return vol;
    }

    static T Add<T>(VolumeProfile p) where T : VolumeComponent
    {
        var c = p.Add<T>(true);
        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    /// <summary>Heavy rain: lit, stretched streaks in a 36 m box that rides above the camera.</summary>
    static void BuildRain(Camera cam)
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(root);
        go.transform.position = cam.transform.position + Vector3.up * 9f;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.duration = 2f;
        main.startLifetime = 1.0f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(12.5f, 15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
        main.startColor = new Color(0.78f, 0.82f, 0.88f, 0.55f);
        main.maxParticles = 24000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        var emission = ps.emission;
        emission.rateOverTime = 18000f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(36f, 36f, 0.5f);
        // The box emits along its local +Z; tipped over (and a few degrees off vertical for wind) it rains down.
        shape.rotation = new Vector3(84f, 10f, 0f);
        // Roofs, the subway and the bridge deck keep it off: drops die on the first thing they hit.
        var col = ps.collision;
        col.enabled = true;
        col.type = ParticleSystemCollisionType.World;
        col.mode = ParticleSystemCollisionMode.Collision3D;
        col.quality = ParticleSystemCollisionQuality.Low;
        col.lifetimeLoss = 1f;
        col.collidesWith = ~(1 << IgnoreRaycast);
        col.enableDynamicColliders = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.035f;
        r.lengthScale = 2f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = mRain;
        go.AddComponent<RainFollow>();
    }

    static void BuildPlayer(Volume volume)
    {
        var parent = Child(root, "Player");
        var player = BlackridgeBuilder.BuildPlayer(parent, BlackridgeBuilder.EnsureTuning());
        player.transform.SetPositionAndRotation(StartPos, Quaternion.identity);
        var blur = volume.GetComponent<SpeedMotionBlur>();
        var so = new SerializedObject(blur);
        so.FindProperty("volume").objectReferenceValue = volume;
        so.FindProperty("player").objectReferenceValue = player;
        so.ApplyModifiedPropertiesWithoutUndo();
        // Dark-zone and light-level readout (F1), as in Blackridge.
        new GameObject("StealthDebugHUD").AddComponent<StealthDebugHUD>().transform.SetParent(parent, false);
    }

    // ------------------------------------------------------------------ geometry kit

    /// <summary>Collects geometry per material, then emits one static mesh (+ collider) per material.</summary>
    sealed class Kit
    {
        readonly Transform parent;
        readonly Dictionary<Material, MB> solid = new Dictionary<Material, MB>(), visual = new Dictionary<Material, MB>();
        public Kit(Transform parent) { this.parent = parent; }
        public Transform Parent => parent;
        public MB this[Material m] { get { if (!solid.TryGetValue(m, out var mb)) solid[m] = mb = new MB(); return mb; } }
        /// <summary>Geometry with no collider (stair treads over a ramp, puddles, washing).</summary>
        public MB Visual(Material m) { if (!visual.TryGetValue(m, out var mb)) visual[m] = mb = new MB(); return mb; }
        public void Flush()
        {
            foreach (var kv in solid) Group(parent, kv.Key.name.Replace("M_PC_", ""), kv.Key, kv.Value, true);
            foreach (var kv in visual) Group(parent, kv.Key.name.Replace("M_PC_", "") + "_Visual", kv.Key, kv.Value, false);
            solid.Clear(); visual.Clear();
        }
    }

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject Group(Transform parent, string name, Material mat, MB mb, bool collide)
    {
        if (mb.Empty) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mesh = mb.ToMesh(parent.name + "_" + name, mat.IsKeywordEnabled("_NORMALMAP"));
        meshes.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = noShadow.Contains(mat) ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
        if (collide && !nonSolid.Contains(mat)) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic |
                                                   StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
        // Guards see through glass and chain-link (TransparentFX is excluded from sight), as in Blackridge.
        // Wet ground and scaffold steel are loud underfoot (PlayerStealth doubles footstep noise on them).
        if (collide && (mat == mTarmac || mat == mPavement || mat == mKerb || mat == mConcrete)) go.AddComponent<NoiseSurface>().label = "wet tarmac";
        else if (collide && (mat == mScaffBoard || mat == mGalv)) go.AddComponent<NoiseSurface>().label = "scaffold";
        if (mat == mChainLink || mat == mShelterGlass)
        {
            go.layer = 1;
            go.AddComponent<SightOccluder>().kind = mat == mChainLink ? SightOccluder.Kind.Fence : SightOccluder.Kind.Glass;
        }
        return go;
    }

    static void SaveMeshes()
    {
        string path = GenDir + "/Chase_Meshes.asset";
        AssetDatabase.CreateAsset(meshes[0], path);
        for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], path);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Axis-aligned box from two corners.</summary>
    static void BB(MB mb, float x0, float y0, float z0, float x1, float y1, float z1) =>
        mb.Box(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)));

    /// <summary>A box rotated by yaw about its own centre; local offsets are relative to <paramref name="origin"/>.</summary>
    static void RB(MB mb, Vector3 origin, float yaw, Vector3 localCentre, Vector3 size)
    {
        var q = Quaternion.Euler(0, yaw, 0);
        mb.Box(origin + q * localCentre, size, q);
    }

    /// <summary>Pitched roof: ridge runs along Z (alongZ) or X, gable triangles at the ends.</summary>
    static void Roof(MB mb, float x0, float x1, float z0, float z1, float eave, float ridge, bool alongZ, float overhang = 0.25f)
    {
        if (alongZ)
        {
            float xm = (x0 + x1) / 2, a = Mathf.Min(x0, x1) - overhang, b = Mathf.Max(x0, x1) + overhang;
            float drop = (ridge - eave) * overhang / ((b - a) / 2 - overhang);
            Vector3 A0 = new Vector3(a, eave - drop, z0), A1 = new Vector3(a, eave - drop, z1), R0 = new Vector3(xm, ridge, z0), R1 = new Vector3(xm, ridge, z1);
            Vector3 B0 = new Vector3(b, eave - drop, z0), B1 = new Vector3(b, eave - drop, z1);
            Slope(mb, A0, A1, R1, R0); Slope(mb, B1, B0, R0, R1);
            Gable(mb, new Vector3(Mathf.Min(x0, x1), eave, z0), new Vector3(Mathf.Max(x0, x1), eave, z0), new Vector3(xm, ridge, z0), Vector3.back);
            Gable(mb, new Vector3(Mathf.Min(x0, x1), eave, z1), new Vector3(Mathf.Max(x0, x1), eave, z1), new Vector3(xm, ridge, z1), Vector3.forward);
        }
        else
        {
            float zm = (z0 + z1) / 2, a = Mathf.Min(z0, z1) - overhang, b = Mathf.Max(z0, z1) + overhang;
            float drop = (ridge - eave) * overhang / ((b - a) / 2 - overhang);
            Vector3 A0 = new Vector3(x0, eave - drop, a), A1 = new Vector3(x1, eave - drop, a), R0 = new Vector3(x0, ridge, zm), R1 = new Vector3(x1, ridge, zm);
            Vector3 B0 = new Vector3(x0, eave - drop, b), B1 = new Vector3(x1, eave - drop, b);
            Slope(mb, A1, A0, R0, R1); Slope(mb, B0, B1, R1, R0);
            Gable(mb, new Vector3(x0, eave, Mathf.Min(z0, z1)), new Vector3(x0, eave, Mathf.Max(z0, z1)), new Vector3(x0, ridge, zm), Vector3.left);
            Gable(mb, new Vector3(x1, eave, Mathf.Min(z0, z1)), new Vector3(x1, eave, Mathf.Max(z0, z1)), new Vector3(x1, ridge, zm), Vector3.right);
        }
    }

    /// <summary>A roof plane, given eave-left, eave-right, ridge-right, ridge-left; faces up.</summary>
    static void Slope(MB mb, Vector3 e0, Vector3 e1, Vector3 r1, Vector3 r0)
    {
        var n = Vector3.Cross(e1 - e0, r0 - e0).normalized;
        if (n.y < 0) n = -n;
        float len = Vector3.Distance(e0, r0);
        mb.Quad(e0, e1, r1, r0, n, new Vector2(0, 0), new Vector2(Vector3.Distance(e0, e1), 0), new Vector2(Vector3.Distance(e0, e1), len), new Vector2(0, len));
        // Underside, so the roof reads solid from below and casts from both faces.
        mb.Quad(e0, r0, r1, e1, -n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
    }

    static void Gable(MB mb, Vector3 a, Vector3 b, Vector3 top, Vector3 normal)
    {
        var ua = new Vector2(Vector3.Dot(a, Vector3.Cross(normal, Vector3.up)), a.y);
        var ub = new Vector2(Vector3.Dot(b, Vector3.Cross(normal, Vector3.up)), b.y);
        var ut = new Vector2(Vector3.Dot(top, Vector3.Cross(normal, Vector3.up)), top.y);
        mb.Tri(a, b, top, normal, normal, normal, ua, ub, ut, normal);
    }

    static Mesh BoxMesh(Vector3 size)
    {
        string key = $"{size.x:0.###}_{size.y:0.###}_{size.z:0.###}";
        if (boxMeshes.TryGetValue(key, out var m)) return m;
        var mb = new MB();
        mb.Box(Vector3.zero, size);
        m = mb.ToMesh("Box_" + key, false);
        meshes.Add(m);
        return boxMeshes[key] = m;
    }

    /// <summary>A separate glowing box (lamp lens, lit window) that a script can switch on and off.</summary>
    static Renderer Glow(Transform parent, string name, Material mat, Vector3 centre, Vector3 size, float yaw = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(centre, Quaternion.Euler(0, yaw, 0));
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ReflectionProbeStatic);
        return mr;
    }

    // ------------------------------------------------------------------ gameplay markers

    static void InvisibleWall(string name, Vector3 centre, Vector3 size)
    {
        var go = new GameObject("Wall_" + name);
        go.transform.SetParent(boundsRoot, false);
        go.transform.position = centre;
        go.AddComponent<BoxCollider>().size = size;
    }

    /// <summary>Invisible wall between two ground points, 4 m tall.</summary>
    static void WallLine(string name, Vector3 a, Vector3 b, float height = 4f)
    {
        var go = new GameObject("Wall_" + name);
        go.transform.SetParent(boundsRoot, false);
        var d = b - a; d.y = 0;
        go.transform.SetPositionAndRotation((a + b) / 2 + Vector3.up * height / 2, Quaternion.LookRotation(d.normalized));
        go.AddComponent<BoxCollider>().size = new Vector3(0.3f, height, d.magnitude);
    }

    static void HidingPlace(string name, Vector3 centre, Vector3 size, float level, float yaw = 0f)
    {
        var go = new GameObject("DarkZone_" + name);
        go.transform.SetParent(zoneRoot, false);
        go.transform.SetPositionAndRotation(centre, Quaternion.Euler(0, yaw, 0));
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = size;
        var z = go.AddComponent<StealthZone>();
        z.kind = StealthZone.Kind.DarkPocket;
        z.designLightLevel = level;
    }

    /// <summary>
    /// Vault or climb over an obstacle running along <paramref name="alongDir"/> through <paramref name="groundCentre"/>.
    /// Long fences are split into links no wider than 1.6 m, so whichever stretch the player runs at is within
    /// the Interactor's 1.5 m "nearby" reach: one prompt, a short hold, one jump. Each piece also carries a NavMesh
    /// link so the hunters can follow (slower than him: HunterBrain's vault time).
    /// </summary>
    static void Vault(string name, Vector3 groundCentre, Vector3 alongDir, float width, float top, string verb = "Vault", string kind = "fence")
    {
        alongDir = alongDir.normalized;
        int n = Mathf.Max(1, Mathf.CeilToInt(width / 1.6f));
        float seg = width / n;
        var rot = Quaternion.LookRotation(Vector3.Cross(alongDir, Vector3.up));
        for (int i = 0; i < n; i++)
        {
            Vector3 c = groundCentre + alongDir * (-width / 2 + seg * (i + 0.5f));
            float anchorY = top + 0.15f;
            var go = new GameObject(n > 1 ? $"Link_{name}_{i + 1}" : "Link_" + name);
            go.transform.SetParent(linkRoot, false);
            // Local X runs along the obstacle, local Z across it. The origin sits just above the top, where the
            // Interactor can see it from either side.
            go.transform.SetPositionAndRotation(new Vector3(c.x, anchorY, c.z), rot);
            float drop = anchorY - groundCentre.y;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(seg, top + 0.9f, 1.2f);
            bc.center = new Vector3(0, (top + 0.9f) / 2 - drop, 0);
            var link = go.AddComponent<TraversalLink>();
            var so = new SerializedObject(link);
            so.FindProperty("verb").stringValue = verb;
            so.FindProperty("mode").enumValueIndex = (int)TraversalLink.Mode.Vault;
            so.FindProperty("topHeight").floatValue = top;
            so.FindProperty("speed").floatValue = top > 1.6f ? 2.8f : 3.8f;
            so.FindProperty("holdSeconds").floatValue = 0.2f;
            so.FindProperty("kind").stringValue = kind;
            so.ApplyModifiedPropertiesWithoutUndo();
            var nl = go.AddComponent<NavMeshLink>();
            nl.startPoint = new Vector3(0, -drop, -0.95f);
            nl.endPoint = new Vector3(0, -drop, 0.95f);
            nl.width = Mathf.Max(0.2f, seg - 0.1f);
            nl.bidirectional = true;
            nl.costModifier = 4f;
        }
    }

    static TraversalLink LinkKind(TraversalLink link, string kind)
    {
        var so = new SerializedObject(link);
        so.FindProperty("kind").stringValue = kind;
        so.FindProperty("holdSeconds").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return link;
    }

    /// <summary>A NavMesh link along a path link (ladder, drop), so the hunters can follow it.</summary>
    static void HunterLink(TraversalLink link, Vector3 from, Vector3 to, bool bidirectional)
    {
        var nl = link.gameObject.AddComponent<NavMeshLink>();
        nl.startPoint = link.transform.InverseTransformPoint(from);
        nl.endPoint = link.transform.InverseTransformPoint(to);
        nl.width = 0.6f;
        nl.bidirectional = bidirectional;
        nl.costModifier = 6f;
    }

    /// <summary>A scripted path (ladder, drop, climbing into a skip). The trigger box is what the player aims at.</summary>
    static TraversalLink PathLink(string name, string verb, Vector3 boxCentre, Vector3 boxSize, bool reversible, float speed, params Vector3[] worldPoints) =>
        PathLinkAt(name, verb, boxCentre, boxSize, reversible, speed, worldPoints[0] + Vector3.up, worldPoints);

    /// <summary>
    /// <paramref name="anchor"/> is the link's position: the point the Interactor measures "standing next to it" from (within
    /// 1.5 m of the body, in clear sight), so it sits where the player starts the move, not in the middle of the trigger box.
    /// </summary>
    static TraversalLink PathLinkAt(string name, string verb, Vector3 boxCentre, Vector3 boxSize, bool reversible, float speed, Vector3 anchor, params Vector3[] worldPoints)
    {
        var go = new GameObject("Link_" + name);
        go.transform.SetParent(linkRoot, false);
        go.transform.position = anchor;
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = boxSize;
        bc.center = boxCentre - anchor;
        var link = go.AddComponent<TraversalLink>();
        var so = new SerializedObject(link);
        so.FindProperty("verb").stringValue = verb;
        so.FindProperty("mode").enumValueIndex = (int)TraversalLink.Mode.Path;
        so.FindProperty("reversible").boolValue = reversible;
        so.FindProperty("speed").floatValue = speed;
        var pts = so.FindProperty("points");
        pts.arraySize = worldPoints.Length;
        for (int i = 0; i < worldPoints.Length; i++) pts.GetArrayElementAtIndex(i).vector3Value = worldPoints[i] - anchor;
        so.ApplyModifiedPropertiesWithoutUndo();
        return link;
    }

    /// <summary>A trigger box (Ignore Raycast) that switches lights on when the player walks in.</summary>
    static TriggeredLights LightTrigger(string name, Vector3 centre, Vector3 size, float delayMin, float delayMax, float hold, Light[] lights, Renderer[] glows)
    {
        var go = new GameObject("Trigger_" + name) { layer = IgnoreRaycast };
        go.transform.SetParent(triggerRoot, false);
        go.transform.position = centre;
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = size;
        var t = go.AddComponent<TriggeredLights>();
        var so = new SerializedObject(t);
        SetArray(so.FindProperty("lights"), lights);
        SetArray(so.FindProperty("glows"), glows);
        so.FindProperty("delayMin").floatValue = delayMin;
        so.FindProperty("delayMax").floatValue = delayMax;
        so.FindProperty("holdSeconds").floatValue = hold;
        so.ApplyModifiedPropertiesWithoutUndo();
        return t;
    }

    static void SetArray(SerializedProperty p, Object[] values)
    {
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    // ------------------------------------------------------------------ lights

    static readonly Color Sodium = new Color(1f, 0.48f, 0.12f);
    static readonly Color PoliceBlue = new Color(0.12f, 0.3f, 1f);
    static readonly Color Fluorescent = new Color(0.82f, 0.92f, 1f);
    static readonly Color Tungsten = new Color(1f, 0.66f, 0.38f);

    static Light MakeLight(Transform parent, string name, LightType type, Vector3 pos, Quaternion rot, Color color, float intensity, float range,
        float spotAngle = 0f, float innerAngle = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var l = go.AddComponent<Light>();
        l.type = type;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        l.useColorTemperature = false;   // Unity 6 defaults new lights to 6570 K, which tints the colours given here
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        if (type == LightType.Spot) { l.spotAngle = spotAngle; l.innerSpotAngle = innerAngle; }
        l.shadows = LightShadows.None;
        lightCount++;
        return l;
    }

    static Light Shadowed(Light l, LightShadowResolution res = LightShadowResolution.Low)
    {
        // URP spot shadows go wrong past about 110 degrees (the pool turns almost black), so shadowed cones are capped.
        if (l.type == LightType.Spot && l.spotAngle > 110f) { l.spotAngle = 110f; l.innerSpotAngle = Mathf.Min(l.innerSpotAngle, 80f); }
        l.shadows = LightShadows.Soft;
        l.shadowResolution = res;
        l.shadowNearPlane = 0.2f;
        l.shadowStrength = 1f;
        shadowCount++;
        return l;
    }

    /// <summary>
    /// Sodium streetlight on the kerb: 6 m column, arm out over the road, a downward spot with hard falloff so
    /// pools are strong and the gaps between them are black. Shadowed, so parked cars and walls cut the pools.
    /// </summary>
    /// <summary>Street-lamp intensities below are relative; this scales them all.</summary>
    const float LampScale = 2.8f;

    static Light StreetLight(Kit k, Transform parent, Vector3 foot, Vector3 armDir, float height = 6f, float intensity = 55f, float range = 15f)
    {
        armDir.y = 0; armDir.Normalize();
        var post = k[mSteel];
        post.Cyl(foot, foot + Vector3.up * height, 0.07f, 8);
        Vector3 head = foot + Vector3.up * height + armDir * 1.1f;
        post.Strut(foot + Vector3.up * (height - 0.05f), head, 0.06f);
        var q = Quaternion.LookRotation(armDir);
        k[mSteel].Box(head + Vector3.up * 0.04f, new Vector3(0.32f, 0.12f, 0.7f), q);
        k[mSodiumLens].Box(head - Vector3.up * 0.04f, new Vector3(0.24f, 0.05f, 0.56f), q);
        var l = MakeLight(parent, "Sodium", LightType.Spot, head - Vector3.up * 0.1f, Quaternion.LookRotation(Vector3.down + armDir * 0.15f, armDir),
            Sodium, intensity * LampScale, range, 110f, 80f);
        // Short unshadowed spill so the facades and front walls either side catch the lamp, without reaching through houses.
        MakeLight(parent, "Sodium_Spill", LightType.Point, head - Vector3.up * 0.4f, Quaternion.identity, Sodium, intensity * 0.45f, 8.5f);
        return Shadowed(l);
    }

    // ------------------------------------------------------------------ probes

    static void Probe(string name, Vector3 boxCentre, Vector3 size, float captureHeight = 1.6f)
    {
        var go = new GameObject("Probe_" + name);
        go.transform.SetParent(probeRoot, false);
        var capture = new Vector3(boxCentre.x, boxCentre.y - size.y / 2 + captureHeight, boxCentre.z);
        go.transform.position = capture;
        var p = go.AddComponent<ReflectionProbe>();
        p.mode = ReflectionProbeMode.Custom;
        p.boxProjection = true;
        p.size = size;
        p.center = boxCentre - capture;
        p.blendDistance = 2f;
        p.resolution = 256;
        p.hdr = true;
        p.nearClipPlane = 0.1f;
        p.farClipPlane = 120f;
        p.backgroundColor = Night;
        p.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probeCount++;
    }

    // ------------------------------------------------------------------ materials

    static Material mTarmac, mPavement, mKerb, mBrickRed, mBrickYellow, mRender, mSlate, mGlassDark, mFrame, mStone, mDoorDark, mDoorRed,
        mWood, mFence, mGrass, mMud, mConcrete, mTile, mSteel, mGalv, mScaffBoard, mPlywood, mShutter, mFascia, mWater, mSheet, mTape,
        mBinBlack, mBinGreen, mPhoneRed, mSkip, mBallast, mRail, mSleeper, mPalisade, mTyre, mWallpaper, mFloorboard, mUniform, mHiVis,
        mCarBlue, mCarSilver, mCarMaroon, mCarBlack, mCarWhite, mPoliceWhite, mPoliceYellow, mPoliceBlueBody, mBlueLensOff,
        mChainLink, mShelterGlass, mRain;
    static Material mSodiumLens, mBlueLens, mChipGlow, mChipSign, mTube, mWindowWarm, mCurtainGlow, mHallGlow, mFloodLens, mBulkhead;
    static readonly HashSet<Material> noShadow = new HashSet<Material>(), nonSolid = new HashSet<Material>();

    static void CreateMaterials()
    {
        Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{BRTex}/T_{n}.png");
        var tarmac = T("Tarmac_Albedo"); var conc = T("Concrete_Albedo"); var brick = T("Brick_Albedo"); var brickN = T("Brick_Height");
        var tile = T("Tile_Albedo"); var tileN = T("Tile_Height"); var grass = T("Grass_Albedo"); var dirt = T("Dirt_Albedo");
        var chain = T("ChainLink_Albedo");

        // Everything outdoors is wet: high smoothness on the ground and roofs, damp sheen on brick.
        mTarmac = Lit("M_PC_TarmacWet", new Color(0.85f, 0.85f, 0.86f), 0.8f, 0f, tarmac, null, 0, 5f);
        mPavement = Lit("M_PC_PavingWet", new Color(0.6f, 0.6f, 0.61f), 0.7f, 0f, conc, null, 0, 2.4f, smoothFromAlpha: false);
        mKerb = Lit("M_PC_Kerb", new Color(0.5f, 0.5f, 0.5f), 0.62f, 0f, conc, null, 0, 1.5f, smoothFromAlpha: false);
        mBrickRed = Lit("M_PC_BrickVictorian", new Color(0.62f, 0.38f, 0.3f), 0.55f, 0f, brick, brickN, 0.8f, 1.8f, smoothFromAlpha: false);
        mBrickYellow = Lit("M_PC_BrickStock", new Color(0.66f, 0.56f, 0.42f), 0.5f, 0f, brick, brickN, 0.8f, 1.8f, smoothFromAlpha: false);
        mRender = Lit("M_PC_RenderPainted", new Color(0.62f, 0.62f, 0.6f), 0.55f, 0f, conc, null, 0, 3f, smoothFromAlpha: false);
        mSlate = Lit("M_PC_SlateWet", new Color(0.13f, 0.14f, 0.16f), 0.76f, 0f, null, null, 0, 1f);
        mGlassDark = Lit("M_PC_WindowDark", new Color(0.015f, 0.017f, 0.02f), 0.97f, 0f, null, null, 0, 1f);
        mFrame = Lit("M_PC_FrameWhite", new Color(0.78f, 0.78f, 0.76f), 0.6f, 0f, null, null, 0, 1f);
        mStone = Lit("M_PC_StoneSill", new Color(0.66f, 0.64f, 0.6f), 0.6f, 0f, conc, null, 0, 1f, smoothFromAlpha: false);
        mDoorDark = Lit("M_PC_DoorBlack", new Color(0.05f, 0.06f, 0.07f), 0.8f, 0f, null, null, 0, 1f);
        mDoorRed = Lit("M_PC_DoorRed", new Color(0.32f, 0.05f, 0.05f), 0.8f, 0f, null, null, 0, 1f);
        mWood = Lit("M_PC_WoodGate", new Color(0.3f, 0.21f, 0.14f), 0.5f, 0f, null, null, 0, 1f);
        mFence = Lit("M_PC_FencePanel", new Color(0.34f, 0.25f, 0.17f), 0.45f, 0f, null, null, 0, 1f);
        mGrass = Lit("M_PC_LawnWet", new Color(0.55f, 0.6f, 0.5f), 0.45f, 0f, grass, null, 0, 2.5f, smoothFromAlpha: false);
        mMud = Lit("M_PC_Mud", new Color(0.34f, 0.29f, 0.24f), 0.72f, 0f, dirt, null, 0, 3f, smoothFromAlpha: false);
        mConcrete = Lit("M_PC_ConcreteWet", new Color(0.46f, 0.46f, 0.45f), 0.7f, 0f, conc, null, 0, 3f, smoothFromAlpha: false);
        mTile = Lit("M_PC_SubwayTile", new Color(0.78f, 0.77f, 0.7f), 0.9f, 0f, tile, tileN, 0.5f, 0.6f);
        mSteel = Lit("M_PC_SteelGrey", new Color(0.3f, 0.31f, 0.32f), 0.7f, 0.6f, null, null, 0, 1f);
        mGalv = Lit("M_PC_Galvanised", new Color(0.55f, 0.56f, 0.57f), 0.7f, 0.9f, null, null, 0, 1f);
        mScaffBoard = Lit("M_PC_ScaffoldBoard", new Color(0.46f, 0.38f, 0.26f), 0.55f, 0f, null, null, 0, 1f);
        mPlywood = Lit("M_PC_Hoarding", new Color(0.18f, 0.22f, 0.2f), 0.6f, 0f, null, null, 0, 1f);
        mShutter = Lit("M_PC_Shutter", new Color(0.32f, 0.33f, 0.34f), 0.75f, 0.6f, null, null, 0, 1f);
        mFascia = Lit("M_PC_Fascia", new Color(0.08f, 0.09f, 0.1f), 0.7f, 0f, null, null, 0, 1f);
        mWater = Lit("M_PC_StandingWater", new Color(0.02f, 0.022f, 0.025f), 0.93f, 0f, null, null, 0, 1f);
        mSheet = Lit("M_PC_Sheet", new Color(0.82f, 0.83f, 0.84f), 0.2f, 0f, null, null, 0, 1f);
        mTape = Lit("M_PC_PoliceTape", new Color(0.85f, 0.88f, 0.95f), 0.5f, 0f, null, null, 0, 1f);
        mBinBlack = Lit("M_PC_BinBlack", new Color(0.04f, 0.045f, 0.05f), 0.75f, 0f, null, null, 0, 1f);
        mBinGreen = Lit("M_PC_BinGreen", new Color(0.06f, 0.16f, 0.08f), 0.75f, 0f, null, null, 0, 1f);
        mPhoneRed = Lit("M_PC_PhoneBoxRed", new Color(0.5f, 0.04f, 0.03f), 0.8f, 0f, null, null, 0, 1f);
        mSkip = Lit("M_PC_SkipYellow", new Color(0.55f, 0.42f, 0.06f), 0.7f, 0.3f, null, null, 0, 1f);
        mBallast = Lit("M_PC_Ballast", new Color(0.3f, 0.29f, 0.28f), 0.5f, 0f, dirt, null, 0, 1.2f, smoothFromAlpha: false);
        mRail = Lit("M_PC_Rail", new Color(0.5f, 0.48f, 0.46f), 0.85f, 1f, null, null, 0, 1f);
        mSleeper = Lit("M_PC_Sleeper", new Color(0.35f, 0.34f, 0.33f), 0.55f, 0f, conc, null, 0, 1f, smoothFromAlpha: false);
        mPalisade = Lit("M_PC_Palisade", new Color(0.15f, 0.2f, 0.17f), 0.7f, 0.4f, null, null, 0, 1f);
        mTyre = Lit("M_PC_Tyre", new Color(0.03f, 0.03f, 0.03f), 0.6f, 0f, null, null, 0, 1f);
        mWallpaper = Lit("M_PC_HallWallpaper", new Color(0.7f, 0.6f, 0.46f), 0.2f, 0f, null, null, 0, 1f);
        mFloorboard = Lit("M_PC_HallFloor", new Color(0.36f, 0.24f, 0.15f), 0.5f, 0f, null, null, 0, 1f);
        mUniform = Lit("M_PC_Uniform", new Color(0.03f, 0.035f, 0.045f), 0.5f, 0f, null, null, 0, 1f);
        mHiVis = Lit("M_PC_HiVis", new Color(0.7f, 0.75f, 0.1f), 0.5f, 0f, null, null, 0, 1f);
        mCarBlue = Lit("M_PC_CarBlue", new Color(0.05f, 0.09f, 0.2f), 0.8f, 0.5f, null, null, 0, 1f);
        mCarSilver = Lit("M_PC_CarSilver", new Color(0.5f, 0.51f, 0.53f), 0.8f, 0.8f, null, null, 0, 1f);
        mCarMaroon = Lit("M_PC_CarMaroon", new Color(0.22f, 0.04f, 0.05f), 0.8f, 0.5f, null, null, 0, 1f);
        mCarBlack = Lit("M_PC_CarBlack", new Color(0.02f, 0.02f, 0.025f), 0.82f, 0.4f, null, null, 0, 1f);
        mCarWhite = Lit("M_PC_CarWhite", new Color(0.75f, 0.76f, 0.77f), 0.8f, 0.3f, null, null, 0, 1f);
        mPoliceWhite = Lit("M_PC_PoliceWhite", new Color(0.82f, 0.83f, 0.84f), 0.88f, 0.2f, null, null, 0, 1f);
        mPoliceYellow = Lit("M_PC_PoliceYellow", new Color(0.75f, 0.78f, 0.05f), 0.8f, 0f, null, null, 0, 1f);
        mPoliceBlueBody = Lit("M_PC_PoliceBlueCheck", new Color(0.03f, 0.08f, 0.35f), 0.8f, 0f, null, null, 0, 1f);
        mBlueLensOff = Lit("M_PC_BlueLensOff", new Color(0.02f, 0.04f, 0.12f), 0.95f, 0f, null, null, 0, 1f);

        System.Action<Material> transparent = m =>
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_BlendModePreserveSpecular", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
        };
        mChainLink = Lit("M_PC_ChainLink", new Color(0.6f, 0.62f, 0.63f), 0.7f, 0.7f, chain, null, 0, 0.6f, smoothFromAlpha: false, configure: transparent);
        mShelterGlass = Lit("M_PC_ShelterGlass", new Color(0.55f, 0.62f, 0.66f, 0.25f), 0.95f, 0f, null, null, 0, 1f, configure: transparent);

        // Rain: lit particles, so streaks only show where a lamp catches them.
        var rain = new Material(Shader.Find("Universal Render Pipeline/Particles/Lit")) { name = "M_PC_Rain" };
        transparent(rain);
        rain.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
        rain.SetColor("_BaseColor", new Color(0.8f, 0.84f, 0.9f, 0.6f));
        rain.SetFloat("_Smoothness", 0.7f);
        mRain = SaveMat(rain);

        mSodiumLens = Unlit("M_PC_SodiumLens", Sodium * 5f);
        mBlueLens = Unlit("M_PC_BlueLens", PoliceBlue * 40f);
        mChipGlow = Unlit("M_PC_ChipShopWindow", Fluorescent * 2.6f);
        mChipSign = Unlit("M_PC_ChipShopSign", new Color(0.9f, 0.96f, 1f) * 4f);
        mTube = Unlit("M_PC_StripTube", new Color(0.85f, 0.93f, 1f) * 6f);
        mWindowWarm = Unlit("M_PC_WindowLit", new Color(1f, 0.55f, 0.22f) * 1.3f);
        mCurtainGlow = Unlit("M_PC_CurtainGlow", new Color(0.9f, 0.5f, 0.22f) * 0.7f);
        mHallGlow = Unlit("M_PC_HallBulb", new Color(1f, 0.7f, 0.4f) * 8f);
        mFloodLens = Unlit("M_PC_FloodLens", new Color(1f, 0.97f, 0.92f) * 30f);
        mBulkhead = Unlit("M_PC_Bulkhead", new Color(1f, 0.78f, 0.55f) * 6f);

        noShadow.Clear(); nonSolid.Clear();
        foreach (var m in new[] { mSodiumLens, mBlueLens, mChipGlow, mChipSign, mTube, mWindowWarm, mCurtainGlow, mHallGlow, mFloodLens, mBulkhead, mWater, mShelterGlass, mTape })
            noShadow.Add(m);
        foreach (var m in new[] { mSodiumLens, mBlueLens, mChipSign, mTube, mHallGlow, mFloodLens, mBulkhead, mWater, mTape, mSheet })
            nonSolid.Add(m);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// Writes the material to its asset, updating an existing one in place: its GUID never changes (the title screen's
    /// backdrop uses these materials too), and an unchanged material leaves its file untouched.
    /// </summary>
    static Material SaveMat(Material m)
    {
        string path = $"{MatDir}/{m.name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(m, existing);
            existing.name = m.name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(m);
            return existing;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Lit(string name, Color tint, float smooth, float metal, Texture2D albedo, Texture2D normal, float normalScale, float tileMetres,
        bool smoothFromAlpha = true, System.Action<Material> configure = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", tint);
        m.SetColor("_Color", tint);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (albedo != null)
        {
            var scale = Vector2.one / tileMetres;
            m.SetTexture("_BaseMap", albedo); m.SetTexture("_MainTex", albedo);
            m.SetTextureScale("_BaseMap", scale); m.SetTextureScale("_MainTex", scale);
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
        return SaveMat(m);
    }

    static Material Unlit(string name, Color hdr)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        m.SetColor("_BaseColor", hdr);
        m.SetColor("_Color", hdr);
        return SaveMat(m);
    }

    /// <summary>World-space text (house number, shop sign), using Blackridge's text material.</summary>
    static void Text(Transform parent, string text, Vector3 pos, Vector3 facing, float height, Color colour)
    {
        var go = new GameObject("Text_" + text);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos + facing * 0.01f, Quaternion.LookRotation(-facing, Vector3.up));
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = 0.1f * height / 0.5f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = colour;
        tm.text = text;
        var mr = go.GetComponent<MeshRenderer>();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(WorldTextMat);
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
    }
}
