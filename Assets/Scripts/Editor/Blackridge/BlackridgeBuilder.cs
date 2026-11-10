using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using MB = CellBlockBuilder.MB;

/// <summary>
/// Builds HMP_Blackridge_Compound: a greybox stealth playground of a walled institutional prison.
/// Site is 220 m (x, west to east) by 170 m (z, south to north); ground at y = 0, tunnels at y = -6.
///
/// Lighting is split with rendering layers: exterior lights (sun, floods, searchlights) only touch exterior
/// shells, and interior lights only touch interior linings, so nothing leaks through walls even without
/// shadows. Every building is a brick shell plus a painted-block lining for that reason.
/// Partial files: Site, CellHouse (+ admin, records), Buildings, Tunnels.
/// </summary>
public static partial class BlackridgeBuilder
{
    const string Root = "Assets/Blackridge";
    const string TexDir = Root + "/Textures";
    const string MatDir = Root + "/Materials";
    const string GenDir = Root + "/Generated";
    const string ScenePath = "Assets/Scenes/HMP_Blackridge_Compound.unity";
    const string ShotDir = "Screenshots/HMP_Blackridge_Compound";
    const uint ExteriorLayer = 1u, InteriorLayer = 2u;

    static readonly List<Mesh> meshes = new List<Mesh>();
    static readonly Dictionary<string, Mesh> boxMeshes = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Transform> coverZones = new Dictionary<string, Transform>();
    static readonly List<ReflectionProbe> probes = new List<ReflectionProbe>();
    static Transform root, lightRoot, coverRoot, darkPockets, routeRoot, probeRoot;
    static Font font;
    static Light sun;
    static int lightCount, shadowedLights;

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Deaths List/Blackridge/Build Compound")]
    static void BuildMenu() => Build(false);

    [MenuItem("Tools/Deaths List/Blackridge/Build Compound (regenerate textures)")]
    static void BuildRegenMenu() => Build(true);

    public static void Build(bool regenerateTextures)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isDirty && s.path != ScenePath)
            {
                Debug.LogError($"[Blackridge] '{s.name}' has unsaved changes. Save it first; the builder opens a new scene.");
                return;
            }
        }
        foreach (var d in new[] { TexDir, MatDir, GenDir }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();

        GenerateTextures(regenerateTextures);
        CreateMaterials();

        AssetDatabase.DeleteAsset(GenDir + "/Blackridge_Meshes.asset");
        meshes.Clear(); boxMeshes.Clear(); coverZones.Clear(); probes.Clear();
        lightCount = shadowedLights = 0;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        root = new GameObject("HMP_Blackridge_Compound").transform;
        lightRoot = Child(root, "Lighting");
        coverRoot = Child(root, "Cover");
        var zones = Child(root, "StealthZones");
        darkPockets = Child(zones, "DarkPockets");
        routeRoot = Child(zones, "Routes");
        probeRoot = Child(root, "ReflectionProbes");

        BuildCharacterPrefabs();
        SetupEnvironment();
        BuildSite(Child(root, "Site"));
        BuildCellHouse(Child(root, "MainCellHouse"));
        BuildAdmin(Child(root, "AdminBlock"));
        BuildRecordsAnnex(Child(root, "RecordsAnnex"));
        BuildDiningHall(Child(root, "DiningHall"));
        BuildWorkshops(Child(root, "Workshops"));
        BuildLaundry(Child(root, "Laundry"));
        BuildInfirmary(Child(root, "Infirmary"));
        BuildChapel(Child(root, "Chapel"));
        BuildSegregation(Child(root, "SegregationUnit"));
        BuildGatehouse(Child(root, "Gatehouse"));
        BuildTunnels(Child(root, "ServiceTunnels"));
        BuildPeople(Child(root, "People"));
        BuildRoutes();
        BuildCameraAndPost();
        BuildStealth(Child(root, "Stealth"));

        SaveMeshes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        BakeProbes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[Blackridge] Built {ScenePath}: {meshes.Count} meshes, {lightCount} lights ({shadowedLights} shadowed), " +
                  $"{root.Find("People/Guards").childCount} guards, {root.Find("People/Prisoners").childCount} prisoners, {darkPockets.childCount} dark pockets, {routeRoot.childCount} routes, {coverRoot.GetComponentsInChildren<Collider>().Length} cover objects.");
    }

    [MenuItem("Tools/Deaths List/Blackridge/Rebake Probes")]
    public static void BakeProbes()
    {
        foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
        {
            string path = $"{GenDir}/Probe_{p.name}.exr";
            if (!Lightmapping.BakeReflectionProbe(p, path)) { Debug.LogError($"[Blackridge] Probe bake failed: {p.name}"); continue; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            p.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            EditorUtility.SetDirty(p);
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    // ------------------------------------------------------------------ screenshots

    [MenuItem("Tools/Deaths List/Blackridge/Capture Shots")]
    public static void CaptureShots()
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[Blackridge] No main camera. Build the compound first."); return; }
        Directory.CreateDirectory(ShotDir);
        const float eye = 1.7f;

        // Top-down: orthographic, north up. Shadow distance is raised only for this render, then restored.
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        float oldShadow = urp != null ? urp.shadowDistance : 0;
        if (urp != null) urp.shadowDistance = 320f;
        cam.orthographic = true;
        cam.orthographicSize = 90f;
        Shot(cam, "01_topdown_compound", new Vector3(110, 220, 85), Quaternion.Euler(90, 0, 0));
        cam.orthographic = false;
        if (urp != null) urp.shadowDistance = oldShadow;

        Shot(cam, "02_atrium_ground", new Vector3(52.5f, eye, 21.2f), new Vector3(170, 5.5f, 22.5f));
        Shot(cam, "03_atrium_gantry", new Vector3(70f, 2 * CH_Level + eye, 17.6f), new Vector3(165, 4.5f, 24.5f));
        float cx = CellCentreX(0, 4);
        Shot(cam, "04_cell_looking_out", new Vector3(cx + 0.55f, CH_Level + 1.55f, 31.9f), new Vector3(cx - 1.2f, CH_Level + 1.9f, 20f));
        Shot(cam, "05_dining_hall", new Vector3(89.2f, eye, 76.2f), new Vector3(112, 1.0f, 96));
        Shot(cam, "06_yard_to_perimeter", new Vector3(58f, eye, 96f), new Vector3(0, 4.5f, 84f));
        Shot(cam, "07_service_tunnel", new Vector3(TunX - 0.4f, TunFloor + eye, 52f), new Vector3(TunX + 0.2f, TunFloor + 1.5f, 95f));
        cam.transform.SetPositionAndRotation(new Vector3(52.5f, eye, 21.2f), Quaternion.LookRotation(Vector3.right));
        Debug.Log($"[Blackridge] Shots saved to {Path.GetFullPath(ShotDir)}");
    }

    static void Shot(Camera cam, string name, Vector3 pos, Vector3 target) =>
        Shot(cam, name, pos, Quaternion.LookRotation(target - pos, Vector3.up));

    static void Shot(Camera cam, string name, Vector3 pos, Quaternion rot)
    {
        cam.transform.SetPositionAndRotation(pos, rot);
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

    // ------------------------------------------------------------------ environment, camera, post

    static void SetupEnvironment()
    {
        var ls = new LightingSettings { name = "Blackridge_Lighting", bakedGI = false, realtimeGI = false };
        AssetDatabase.DeleteAsset(GenDir + "/Blackridge_Lighting.lighting");
        AssetDatabase.CreateAsset(ls, GenDir + "/Blackridge_Lighting.lighting");
        Lightmapping.lightingSettings = ls;

        var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "M_BR_Sky" };
        sky.SetFloat("_SunSize", 0.035f);
        sky.SetFloat("_AtmosphereThickness", 1.15f);
        sky.SetColor("_SkyTint", new Color(0.46f, 0.5f, 0.58f));
        sky.SetColor("_GroundColor", new Color(0.22f, 0.22f, 0.23f));
        sky.SetFloat("_Exposure", 0.85f);
        SaveMat(sky);

        // Late afternoon: a low sun gives long building shadows and daylight through the clerestories.
        sun = MakeLight(lightRoot, "Sun", LightType.Directional, Vector3.zero, Quaternion.Euler(17f, 45f, 0), 1.7f, 0, ExteriorLayer, 5200f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.92f;

        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;          // low ambient keeps lit/unlit contrast readable
        RenderSettings.ambientSkyColor = new Color(0.13f, 0.14f, 0.16f);
        RenderSettings.ambientEquatorColor = new Color(0.1f, 0.1f, 0.105f);
        RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.05f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 0.7f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0028f;
        RenderSettings.fogColor = new Color(0.42f, 0.45f, 0.5f);
        DynamicGI.UpdateEnvironment();
    }

    static void BuildCameraAndPost()
    {
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.SetParent(root);
        camGo.transform.SetPositionAndRotation(new Vector3(52.5f, 1.7f, 21.2f), Quaternion.LookRotation(Vector3.right));
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 450f;
        cam.allowHDR = true;
        var cd = cam.GetUniversalAdditionalCameraData();
        cd.renderPostProcessing = true;
        cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cd.antialiasingQuality = AntialiasingQuality.High;

        string path = Root + "/Blackridge_Volume.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        var tone = Add<Tonemapping>(profile); tone.mode.value = TonemappingMode.ACES;
        var ca = Add<ColorAdjustments>(profile);
        ca.postExposure.value = 0.45f; ca.contrast.value = 12f; ca.saturation.value = -8f;
        var bloom = Add<Bloom>(profile); bloom.threshold.value = 1.1f; bloom.intensity.value = 0.45f; bloom.scatter.value = 0.6f;
        var vig = Add<Vignette>(profile); vig.intensity.value = 0.22f; vig.smoothness.value = 0.4f;
        var wb = Add<WhiteBalance>(profile); wb.temperature.value = -4f;
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var vol = new GameObject("PostProcessVolume").AddComponent<Volume>();
        vol.transform.SetParent(root);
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

    // ------------------------------------------------------------------ geometry kit

    /// <summary>Collects geometry per material, then emits one static mesh (+ collider) per material.</summary>
    sealed class Kit
    {
        readonly Transform parent;
        readonly bool interior;
        readonly Dictionary<Material, MB> parts = new Dictionary<Material, MB>();
        readonly Dictionary<Material, MB> visual = new Dictionary<Material, MB>();
        public Kit(Transform parent, bool interior) { this.parent = parent; this.interior = interior; }
        public bool Interior => interior;
        public Transform Parent => parent;
        public MB this[Material m] { get { if (!parts.TryGetValue(m, out var mb)) parts[m] = mb = new MB(); return mb; } }
        /// <summary>Geometry with no collider, e.g. stair treads that an invisible ramp stands in for.</summary>
        public MB Visual(Material m) { if (!visual.TryGetValue(m, out var mb)) visual[m] = mb = new MB(); return mb; }
        public void Flush()
        {
            string prefix = interior ? "Int_" : "Ext_";
            foreach (var kv in parts)
                Group(parent, prefix + kv.Key.name.Replace("M_BR_", ""), kv.Key, kv.Value, interior);
            foreach (var kv in visual)
                Group(parent, prefix + kv.Key.name.Replace("M_BR_", "") + "_StairTreads", kv.Key, kv.Value, interior, collide: false);
            parts.Clear(); visual.Clear();
        }
    }

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject Group(Transform parent, string name, Material mat, MB mb, bool interior, bool collide = true)
    {
        if (mb.Empty) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mesh = mb.ToMesh(parent.name + "_" + name, mat.IsKeywordEnabled("_NORMALMAP"));   // tangents only where a normal map needs them
        meshes.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.renderingLayerMask = interior ? InteriorLayer : ExteriorLayer;
        mr.shadowCastingMode = noShadow.Contains(mat) ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
        if (collide && !nonSolid.Contains(mat)) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic |
                                                   StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
        // Stealth: guards see through glass, chain-link and nets (TransparentFX is excluded from sight);
        // wet concrete and steel are loud underfoot.
        if (mat == mGlass || mat == mGlassFrosted || mat == mChainLink || mat == mNet)
        {
            go.layer = 1;
            go.AddComponent<SightOccluder>().kind = mat == mNet ? SightOccluder.Kind.Net : mat == mChainLink ? SightOccluder.Kind.Fence
                                                  : mat == mGlassFrosted ? SightOccluder.Kind.FrostedGlass : SightOccluder.Kind.Glass;
        }
        string loud = collide ? LoudSurfaceLabel(parent, mat) : null;
        if (loud != null) go.AddComponent<NoiseSurface>().label = loud;
        return go;
    }

    /// <summary>Wet tarmac outside, the damp tunnel floors, and steel (gantries, stairs, gratings, steel fittings).</summary>
    static string LoudSurfaceLabel(Transform parent, Material mat)
    {
        if (mat == mTarmac) return "wet concrete";
        if (mat == mFloor && parent.parent != null && parent.parent.name == "ServiceTunnels") return "wet concrete";
        if (mat == mSteelYellow || mat == mSteelGrey || mat == mStainless) return "steel";
        return null;
    }

    static void MarkTrolley(GameObject cover, string kind)
    {
        if (!kind.Contains("Trolley") && !kind.Contains("Cart") && !kind.Contains("RollCage")) return;
        var s = cover.AddComponent<NoiseSurface>();
        s.label = "trolley";
        s.noisyToBump = true;
    }

    static void SaveMeshes()
    {
        string path = GenDir + "/Blackridge_Meshes.asset";
        AssetDatabase.CreateAsset(meshes[0], path);
        for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], path);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ walls, slabs, stairs

    /// <summary>An opening in a wall. s is the absolute centre coordinate along the wall (x or z).</summary>
    struct Op
    {
        public float s, w, y0, y1;
        public bool glass;
        public static Op Door(float s, float w = 1f, float h = 2.2f) => new Op { s = s, w = w, y0 = 0, y1 = h };
        public static Op Win(float s, float w, float sill, float head, bool glass = true) => new Op { s = s, w = w, y0 = sill, y1 = head, glass = glass };
    }

    static List<Op> Ops(params Op[] ops) => new List<Op>(ops);

    /// <summary>Axis-aligned wall on the centre line a-b, base y, height h, thickness t, with openings.</summary>
    static void Wall(MB mb, MB glass, float ax, float az, float bx, float bz, float y, float h, float t, IList<Op> ops = null)
    {
        bool alongX = Mathf.Abs(bx - ax) >= Mathf.Abs(bz - az);
        float a0 = alongX ? Mathf.Min(ax, bx) : Mathf.Min(az, bz);
        float a1 = alongX ? Mathf.Max(ax, bx) : Mathf.Max(az, bz);
        float c = alongX ? az : ax;
        void Piece(float s0, float s1, float y0, float y1)
        {
            s0 = Mathf.Max(s0, a0); s1 = Mathf.Min(s1, a1);
            if (s1 - s0 < 0.005f || y1 - y0 < 0.005f) return;
            var centre = alongX ? new Vector3((s0 + s1) / 2, y + (y0 + y1) / 2, c) : new Vector3(c, y + (y0 + y1) / 2, (s0 + s1) / 2);
            var size = alongX ? new Vector3(s1 - s0, y1 - y0, t) : new Vector3(t, y1 - y0, s1 - s0);
            mb.Box(centre, size);
        }
        float cur = a0;
        if (ops != null)
        {
            var sorted = new List<Op>(ops);
            sorted.Sort((p, q) => p.s.CompareTo(q.s));
            foreach (var op in sorted)
            {
                float o0 = op.s - op.w / 2, o1 = op.s + op.w / 2;
                if (o1 <= a0 || o0 >= a1) continue;
                Piece(cur, o0, 0, h);
                Piece(o0, o1, 0, Mathf.Min(op.y0, h));
                Piece(o0, o1, Mathf.Max(op.y1, 0), h);
                if (op.glass && glass != null)
                {
                    var gc = alongX ? new Vector3(op.s, y + (op.y0 + op.y1) / 2, c) : new Vector3(c, y + (op.y0 + op.y1) / 2, op.s);
                    glass.Box(gc, alongX ? new Vector3(op.w, op.y1 - op.y0, 0.03f) : new Vector3(0.03f, op.y1 - op.y0, op.w));
                }
                cur = Mathf.Max(cur, o1);
            }
        }
        Piece(cur, a1, 0, h);
    }

    /// <summary>
    /// Building enclosure: exterior shell (ext kit) and a painted lining just inside it (int kit),
    /// both with the same openings. sides is any of "SNWE".
    /// </summary>
    static void Shell(Kit ext, Kit inn, Material shell, Material lining, float x0, float z0, float x1, float z1, float y, float h, float t,
        IList<Op> s, IList<Op> n, IList<Op> w, IList<Op> e, string sides = "SNWE", float liningH = -1f)
    {
        var g = ext[mGlass];
        if (sides.Contains("S")) Wall(ext[shell], g, x0, z0 + t / 2, x1, z0 + t / 2, y, h, t, s);
        if (sides.Contains("N")) Wall(ext[shell], g, x0, z1 - t / 2, x1, z1 - t / 2, y, h, t, n);
        if (sides.Contains("W")) Wall(ext[shell], g, x0 + t / 2, z0 + t, x0 + t / 2, z1 - t, y, h, t, w);
        if (sides.Contains("E")) Wall(ext[shell], g, x1 - t / 2, z0 + t, x1 - t / 2, z1 - t, y, h, t, e);
        if (inn == null) return;
        const float lt = 0.06f;
        float lh = liningH > 0 ? liningH : h;
        var L = inn[lining];
        if (sides.Contains("S")) Wall(L, null, x0 + t, z0 + t + lt / 2, x1 - t, z0 + t + lt / 2, y, lh, lt, s);
        if (sides.Contains("N")) Wall(L, null, x0 + t, z1 - t - lt / 2, x1 - t, z1 - t - lt / 2, y, lh, lt, n);
        if (sides.Contains("W")) Wall(L, null, x0 + t + lt / 2, z0 + t + lt, x0 + t + lt / 2, z1 - t - lt, y, lh, lt, w);
        if (sides.Contains("E")) Wall(L, null, x1 - t - lt / 2, z0 + t + lt, x1 - t - lt / 2, z1 - t - lt, y, lh, lt, e);
    }

    /// <summary>Flat roof (ext), ceiling lining (int) and parapet for a rectangular building.</summary>
    static void FlatRoof(Kit ext, Kit inn, float x0, float z0, float x1, float z1, float top, float t, float parapet = 0.8f)
    {
        ext[mRoof].Box(new Vector3((x0 + x1) / 2, top - 0.2f, (z0 + z1) / 2), new Vector3(x1 - x0, 0.4f, z1 - z0));
        inn?[mBlockGrey].Box(new Vector3((x0 + x1) / 2, top - 0.43f, (z0 + z1) / 2), new Vector3(x1 - x0 - 2 * t, 0.05f, z1 - z0 - 2 * t));
        if (parapet <= 0) return;
        var b = ext[mBrick];
        float py = top + parapet / 2;
        b.Box(new Vector3((x0 + x1) / 2, py, z0 + 0.15f), new Vector3(x1 - x0, parapet, 0.3f));
        b.Box(new Vector3((x0 + x1) / 2, py, z1 - 0.15f), new Vector3(x1 - x0, parapet, 0.3f));
        b.Box(new Vector3(x0 + 0.15f, py, (z0 + z1) / 2), new Vector3(0.3f, parapet, z1 - z0));
        b.Box(new Vector3(x1 - 0.15f, py, (z0 + z1) / 2), new Vector3(0.3f, parapet, z1 - z0));
    }

    /// <summary>Horizontal slab top at 'top', thickness th, with rectangular holes (Rect uses x,z).</summary>
    static void Slab(MB mb, float x0, float z0, float x1, float z1, float top, float th, params Rect[] holes)
    {
        var rects = new List<Rect> { Rect.MinMaxRect(x0, z0, x1, z1) };
        foreach (var h in holes)
        {
            var next = new List<Rect>();
            foreach (var r in rects) Subtract(r, h, next);
            rects = next;
        }
        foreach (var r in rects)
            if (r.width > 0.01f && r.height > 0.01f)
                mb.Box(new Vector3(r.center.x, top - th / 2, r.center.y), new Vector3(r.width, th, r.height));
    }

    static void Subtract(Rect r, Rect h, List<Rect> output)
    {
        if (!r.Overlaps(h)) { output.Add(r); return; }
        float hx0 = Mathf.Max(h.xMin, r.xMin), hx1 = Mathf.Min(h.xMax, r.xMax);
        float hy0 = Mathf.Max(h.yMin, r.yMin), hy1 = Mathf.Min(h.yMax, r.yMax);
        if (hy0 > r.yMin) output.Add(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, hy0));
        if (hy1 < r.yMax) output.Add(Rect.MinMaxRect(r.xMin, hy1, r.xMax, r.yMax));
        if (hx0 > r.xMin) output.Add(Rect.MinMaxRect(r.xMin, hy0, hx0, hy1));
        if (hx1 < r.xMax) output.Add(Rect.MinMaxRect(hx1, hy0, r.xMax, hy1));
    }

    /// <summary>Straight flight. start = centre of the bottom edge at floor level; rises along horizontal dir.</summary>
    /// <summary>Sides of a flight, facing up it, that get an invisible guide wall.</summary>
    [System.Flags] enum Guides { None = 0, Left = 1, Right = 2, Both = 3 }

    /// <summary>
    /// Straight flight. The treads (and stringers) are visual only: the player walks on one invisible ramp
    /// per flight instead (see <see cref="StairColliders"/>), so the capsule glides up rather than catching on
    /// tread edges and open risers. Solid flights fill down to start.y, or, with a waist, leave a stepped soffit
    /// that thick under each tread so flights can be stacked with headroom. Honours the visual MB's Xf.
    /// </summary>
    static void Flight(Kit k, Material m, Vector3 start, Vector3 dir, float width, float rise, int risers, float tread, bool solid,
                       bool stringers = false, Guides guides = Guides.Both, float leftOffset = -1f, float rightOffset = -1f, float waist = 0f, float guideStopShort = 0f)
    {
        var steps = k.Visual(m);
        var q = Quaternion.LookRotation(dir, Vector3.up);
        float riser = rise / risers;
        for (int i = 1; i <= risers; i++)
        {
            float top = start.y + riser * i;
            var c = start + dir * (tread * (i - 0.5f));
            float bottom = waist > 0f ? Mathf.Max(start.y, top - riser - waist) : start.y;
            if (solid) steps.Box(new Vector3(c.x, (top + bottom) / 2, c.z), new Vector3(width, top - bottom, tread), q);
            else steps.Box(new Vector3(c.x, top - 0.025f, c.z), new Vector3(width, 0.05f, tread + 0.02f), q);
        }
        if (stringers)
        {
            var side = Vector3.Cross(Vector3.up, dir).normalized;
            var end = start + dir * (tread * risers) + Vector3.up * rise;
            foreach (float sgn in new[] { -1f, 1f })
            {
                var off = side * (sgn * (width / 2 + 0.03f)) + Vector3.down * 0.12f;
                steps.Strut(start + off, end + off, 0.05f, 0.25f);
            }
        }
        StairColliders(k.Parent, steps.Xf, start, dir, width, rise, tread * risers, tread, guides,
                       leftOffset < 0f ? width / 2 : leftOffset, rightOffset < 0f ? width / 2 : rightOffset, LoudSurfaceLabel(k.Parent, m), guideStopShort);
    }

    /// <summary>
    /// Invisible walking surface for one flight, on Ignore Raycast so it is solid for the player but does not
    /// block guard sight: a ramp along the pitch through the middle of each tread (feet sit within half a riser
    /// of the treads), a flat cap over the top half-tread so it meets the landing flush, and optional smooth guide
    /// walls along the railings so the capsule slides along them instead of snagging on posts. Guide walls start
    /// 0.7 m up the flight because a wall square to the pitch leans back over the bottom landing.
    /// </summary>
    static void StairColliders(Transform parent, Matrix4x4 xf, Vector3 start, Vector3 dir, float width, float rise, float run, float tread,
                               Guides guides, float leftOffset, float rightOffset, string surface, float guideStopShort = 0f)
    {
        var root = parent.Find("StairColliders");
        if (root == null) root = Child(parent, "StairColliders");
        int n = root.childCount;

        var a = xf.MultiplyPoint3x4(start - dir * (tread / 2));
        var b = xf.MultiplyPoint3x4(start + dir * (run - tread / 2) + Vector3.up * rise);
        var d = xf.MultiplyVector(dir).normalized;
        var right = Vector3.Cross(Vector3.up, d).normalized;
        var along = (b - a).normalized;
        var normal = Vector3.Cross(along, right).normalized;
        var rot = Quaternion.LookRotation(along, normal);
        float len = Vector3.Distance(a, b);

        StairBox(root, $"Ramp_{n}", (a + b) / 2 - normal * 0.1f, rot, new Vector3(width, 0.2f, len), surface);
        StairBox(root, $"Ramp_{n}_Top", b + d * (tread / 4) - Vector3.up * 0.1f, Quaternion.LookRotation(d), new Vector3(width, 0.2f, tread / 2), surface);

        // Guide walls: sloped slabs with vertical ends, from the first riser to the head of the flight, so they
        // finish flush with the landing openings. (A box tilted to the pitch has ends square to the slope that
        // lean back over the landings, and the capsule wedges against the leaning edge.)
        var foot = xf.MultiplyPoint3x4(start);
        // guideStopShort leaves the top of the flight open at the sides, for stairs left sideways at the head.
        var head = xf.MultiplyPoint3x4(start + dir * (run - guideStopShort) + Vector3.up * (rise * (1f - guideStopShort / run)));
        float footY = foot.y + rise / run * (tread / 2);   // ramp height over the first riser
        foreach (var (flag, sgn) in new[] { (Guides.Left, -1f), (Guides.Right, 1f) })
        {
            if ((guides & flag) == 0) continue;
            var o = right * (sgn * (sgn < 0 ? leftOffset : rightOffset));
            var go = new GameObject($"Ramp_{n}_Guide{(sgn < 0 ? "L" : "R")}") { layer = 2 };
            go.transform.SetParent(root, false);
            var v = new List<Vector3>();
            foreach (float w in new[] { -0.05f, 0.05f })
            {
                var e = o + right * w;
                v.Add(new Vector3(foot.x, footY - 0.1f, foot.z) + e);
                v.Add(new Vector3(head.x, head.y - 0.1f, head.z) + e);
                v.Add(new Vector3(head.x, head.y + 1.15f, head.z) + e);
                v.Add(new Vector3(foot.x, footY + 1.15f, foot.z) + e);
            }
            var mesh = new Mesh { name = $"{parent.name}_StairGuide_{n}{(sgn < 0 ? "L" : "R")}", vertices = v.ToArray(),
                                  triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 0, 4, 5, 0, 5, 1, 3, 2, 6, 3, 6, 7, 0, 3, 7, 0, 7, 4, 1, 5, 6, 1, 6, 2 } };
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
        }
    }

    static void StairBox(Transform root, string name, Vector3 pos, Quaternion rot, Vector3 size, string surface)
    {
        var go = new GameObject(name) { layer = 2 };   // Ignore Raycast: excluded from guard sight, still hit by the footstep ray
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.AddComponent<BoxCollider>().size = size;
        if (surface != null) go.AddComponent<NoiseSurface>().label = surface;
    }

    static void Railing(MB mb, Vector3 a, Vector3 b, float h = 1.05f)
    {
        float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
        if (len < 0.1f) return;
        int posts = Mathf.Max(1, Mathf.CeilToInt(len / 1.5f));
        for (int i = 0; i <= posts; i++)
        {
            var p = Vector3.Lerp(a, b, i / (float)posts);
            mb.Box(p + Vector3.up * h / 2, new Vector3(0.05f, h, 0.05f));
        }
        mb.Strut(a + Vector3.up * h, b + Vector3.up * h, 0.055f);
        mb.Strut(a + Vector3.up * h * 0.5f, b + Vector3.up * h * 0.5f, 0.03f);
    }

    /// <summary>Railing from a to b along x or z, skipping gaps given as (start, end) along that axis.</summary>
    static void RailRun(MB mb, Vector3 a, Vector3 b, params Vector2[] gaps)
    {
        bool alongX = Mathf.Abs(b.x - a.x) >= Mathf.Abs(b.z - a.z);
        float s0 = alongX ? Mathf.Min(a.x, b.x) : Mathf.Min(a.z, b.z), s1 = alongX ? Mathf.Max(a.x, b.x) : Mathf.Max(a.z, b.z);
        var list = new List<Vector2>(gaps);
        list.Sort((p, q) => p.x.CompareTo(q.x));
        float cur = s0;
        Vector3 At(float s) => alongX ? new Vector3(s, a.y, a.z) : new Vector3(a.x, a.y, s);
        foreach (var g in list)
        {
            if (g.x > cur) Railing(mb, At(cur), At(Mathf.Min(g.x, s1)));
            cur = Mathf.Max(cur, g.y);
        }
        if (cur < s1) Railing(mb, At(cur), At(s1));
    }

    /// <summary>
    /// Two-lane switchback core. Local frame: floor at origin, lanes along +x. Needs a floor hole of
    /// local x 0..4.2, z 0..2.6 on every upper storey; arrive and leave from local x &lt; 0.
    /// </summary>
    static void Switchback(Kit k, Material stepMat, Material railMat, Vector3 origin, float yaw, float storeyH, int storeys)
    {
        var xf = Matrix4x4.TRS(origin, Quaternion.Euler(0, yaw, 0), Vector3.one);
        MB steps = k.Visual(stepMat), landings = k[stepMat], rails = k[railMat];
        steps.Xf = landings.Xf = rails.Xf = xf;
        float half = storeyH / 2;
        for (int s = 0; s < storeys; s++)
        {
            float y = s * storeyH;
            // Waisted so the flight above leaves headroom over this one (they share a footprint).
            Flight(k, stepMat, new Vector3(0, y, 0.6f), Vector3.right, 1.2f, half, 10, 0.28f, true, leftOffset: 0.75f, waist: 0.2f);
            landings.Box(new Vector3(3.5f, y + half - 0.1f, 1.3f), new Vector3(1.4f, 0.2f, 2.6f));
            Flight(k, stepMat, new Vector3(2.8f, y + half, 2.0f), Vector3.left, 1.2f, half, 10, 0.28f, true, leftOffset: 0.65f, waist: 0.2f);
            Railing(rails, new Vector3(0, y, 1.35f), new Vector3(2.8f, y + half, 1.35f), 0.95f);
            Railing(rails, new Vector3(2.8f, y + half, 1.35f), new Vector3(0, y + storeyH, 1.35f), 0.95f);
        }
        steps.Xf = landings.Xf = rails.Xf = Matrix4x4.identity;
    }

    static void Ladder(MB mb, Vector3 baseAtWall, Vector3 outward, float height)
    {
        var side = Vector3.Cross(Vector3.up, outward).normalized;
        var c = baseAtWall + outward * 0.2f;
        foreach (float s in new[] { -0.22f, 0.22f })
            mb.Box(c + side * s + Vector3.up * (height + 1f) / 2, new Vector3(0.05f, height + 1f, 0.05f));
        for (float y = 0.3f; y < height + 0.9f; y += 0.3f)
            mb.Strut(c - side * 0.22f + Vector3.up * y, c + side * 0.22f + Vector3.up * y, 0.03f);
    }

    /// <summary>Fence along a straight line: chain-link panels (mesh) or a low post-and-rail fence.</summary>
    static void Fence(Kit k, Vector3 a, Vector3 b, float h, bool chainLink, params Vector2[] gaps)
    {
        bool alongX = Mathf.Abs(b.x - a.x) >= Mathf.Abs(b.z - a.z);
        float s0 = alongX ? Mathf.Min(a.x, b.x) : Mathf.Min(a.z, b.z), s1 = alongX ? Mathf.Max(a.x, b.x) : Mathf.Max(a.z, b.z);
        float c = alongX ? a.z : a.x;
        Vector3 At(float s, float y) => alongX ? new Vector3(s, y, c) : new Vector3(c, y, s);
        var list = new List<Vector2>(gaps);
        list.Sort((p, q) => p.x.CompareTo(q.x));
        var spans = new List<Vector2>();
        float cur = s0;
        foreach (var g in list) { if (g.x > cur) spans.Add(new Vector2(cur, g.x)); cur = Mathf.Max(cur, g.y); }
        if (cur < s1) spans.Add(new Vector2(cur, s1));
        var post = k[mSteelGrey];
        foreach (var sp in spans)
        {
            float len = sp.y - sp.x;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 3f));
            for (int i = 0; i <= n; i++) post.Box(At(Mathf.Lerp(sp.x, sp.y, i / (float)n), h / 2), new Vector3(0.08f, h, 0.08f));
            post.Strut(At(sp.x, h), At(sp.y, h), 0.05f);
            if (chainLink)
            {
                var mid = At((sp.x + sp.y) / 2, h / 2);
                k[mChainLink].Box(mid, alongX ? new Vector3(len, h, 0.01f) : new Vector3(0.01f, h, len));
            }
            else post.Strut(At(sp.x, h * 0.5f), At(sp.y, h * 0.5f), 0.04f);
        }
    }

    // ------------------------------------------------------------------ lights

    static Light MakeLight(Transform parent, string name, LightType type, Vector3 pos, Quaternion rot, float intensity, float range, uint layers, float kelvin = 0f, Color? color = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var l = go.AddComponent<Light>();
        l.type = type;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        l.useColorTemperature = kelvin > 0;
        if (kelvin > 0) l.colorTemperature = kelvin;
        l.color = color ?? Color.white;
        l.intensity = intensity;
        if (type != LightType.Directional) l.range = range;
        l.shadows = LightShadows.None;
        l.GetUniversalAdditionalLightData().renderingLayers = layers;
        lightCount++;
        return l;
    }

    static void Shadowed(Light l, LightShadows type = LightShadows.Soft, LightShadowResolution res = LightShadowResolution.Low)
    {
        l.shadows = type;
        l.shadowResolution = res;
        l.shadowNearPlane = 0.2f;
        shadowedLights++;
    }

    /// <summary>Ceiling fluorescent: an emissive tube in the kit plus a wide downward spot (interior layer).</summary>
    static Light Fluoro(Kit k, Transform parent, Vector3 pos, bool alongX, float range = 5.5f, float intensity = 10f, float kelvin = 5000f)
    {
        k[mTube].Box(pos + Vector3.up * 0.03f, alongX ? new Vector3(1.2f, 0.05f, 0.12f) : new Vector3(0.12f, 0.05f, 1.2f));
        k[mSteelGrey].Box(pos + Vector3.up * 0.08f, alongX ? new Vector3(1.3f, 0.05f, 0.22f) : new Vector3(0.22f, 0.05f, 1.3f));
        var l = MakeLight(parent, "Fluorescent", LightType.Spot, pos, Quaternion.Euler(90, 0, 0), intensity, range, k.Interior ? InteriorLayer : ExteriorLayer, kelvin);
        l.spotAngle = 155f;
        l.innerSpotAngle = 100f;
        return l;
    }

    /// <summary>Caged bulb on a ceiling or wall, with a warm point light.</summary>
    static Light CagedBulb(Kit k, Transform parent, Vector3 pos, float range = 6f, float intensity = 1.6f, float kelvin = 2700f)
    {
        k[mBulb].Sphere(pos, 0.06f, 8);
        var cage = k[mSteelGrey];
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI / 2;
            var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.09f;
            cage.Cyl(pos + o + Vector3.down * 0.1f, pos + o + Vector3.up * 0.12f, 0.008f, 4, false);
        }
        cage.Cyl(pos + Vector3.up * 0.12f, pos + Vector3.up * 0.16f, 0.1f, 8);
        return MakeLight(parent, "CagedBulb", LightType.Point, pos, Quaternion.identity, intensity, range, k.Interior ? InteriorLayer : ExteriorLayer, kelvin);
    }

    // ------------------------------------------------------------------ signage

    static Material textMat;

    /// <summary>Wall sign facing along 'normal' (towards the reader), on an optional backing plate.</summary>
    static void Sign(Kit k, Transform parent, string text, Vector3 pos, Vector3 normal, float textH, Material plate, Color textCol)
    {
        var rot = Quaternion.LookRotation(-normal, Vector3.up);
        if (plate != null)
        {
            float w = textH * 0.72f * text.Length + textH * 1.2f, h = textH * 2.1f;
            k[plate].Box(pos - normal * 0.012f, new Vector3(w, h, 0.02f), rot);
        }
        var go = new GameObject("Sign_" + text);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos + normal * 0.004f, rot);
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = 0.1f * textH / 0.5f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = textCol;
        tm.text = text;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = textMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.renderingLayerMask = k.Interior ? InteriorLayer : ExteriorLayer;
    }

    static readonly Color Ink = new Color(0.08f, 0.08f, 0.08f), Paper = new Color(0.96f, 0.96f, 0.94f), Warning = new Color(0.8f, 0.06f, 0.05f);

    // ------------------------------------------------------------------ cover, stealth markers, probes

    static Transform CoverZone(string zone)
    {
        if (!coverZones.TryGetValue(zone, out var t)) coverZones[zone] = t = Child(coverRoot, zone);
        return t;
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

    /// <summary>A single box of cover with its own collider, so the stealth system can find it.</summary>
    static GameObject CoverBox(string zone, string kind, Material mat, Vector3 bottomCentre, Vector3 size, float yaw, bool interior)
    {
        var go = new GameObject("Cover_" + kind);
        go.transform.SetParent(CoverZone(zone), false);
        go.transform.SetPositionAndRotation(bottomCentre + Vector3.up * size.y / 2, Quaternion.Euler(0, yaw, 0));
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.renderingLayerMask = interior ? InteriorLayer : ExteriorLayer;
        go.AddComponent<BoxCollider>().size = size;
        MarkTrolley(go, kind);
        return go;
    }

    /// <summary>Multi-part cover object built in local space (origin at the base centre).</summary>
    static GameObject CoverParts(string zone, string kind, Vector3 pos, float yaw, bool interior, Vector3 colliderSize, params (Material mat, MB mb)[] parts)
    {
        var go = new GameObject("Cover_" + kind);
        go.transform.SetParent(CoverZone(zone), false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        foreach (var (mat, mb) in parts)
        {
            if (mb.Empty) continue;
            var part = new GameObject(mat.name.Replace("M_BR_", ""));
            part.transform.SetParent(go.transform, false);
            var mesh = mb.ToMesh($"{kind}_{mat.name}", false);
            meshes.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = part.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.renderingLayerMask = interior ? InteriorLayer : ExteriorLayer;
        }
        var bc = go.AddComponent<BoxCollider>();
        bc.size = colliderSize;
        bc.center = Vector3.up * colliderSize.y / 2;
        MarkTrolley(go, kind);
        return go;
    }

    static void DarkPocket(string name, Vector3 centre, Vector3 size, float level = 0.15f)
    {
        var go = new GameObject("DarkPocket_" + name);
        go.transform.SetParent(darkPockets, false);
        go.transform.position = centre;
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = size;
        var z = go.AddComponent<StealthZone>();
        z.kind = StealthZone.Kind.DarkPocket;
        z.designLightLevel = level;
    }

    static void Route(string from, string to, StealthRoute.Exposure exposure, params Vector3[] points)
    {
        var go = new GameObject($"Route_{from}_to_{to}_{(exposure == StealthRoute.Exposure.FastExposed ? "Fast" : "Covered")}");
        go.transform.SetParent(routeRoot, false);
        var r = go.AddComponent<StealthRoute>();
        r.exposure = exposure; r.from = from; r.to = to;
        for (int i = 0; i < points.Length; i++)
        {
            var wp = new GameObject($"WP_{i:00}").transform;
            wp.SetParent(go.transform, false);
            wp.position = points[i];
        }
    }

    static void Probe(string name, Vector3 capture, Vector3 boxCentre, Vector3 size)
    {
        var go = new GameObject("Probe_" + name);
        go.transform.SetParent(probeRoot, false);
        go.transform.position = capture;
        var p = go.AddComponent<ReflectionProbe>();
        p.mode = ReflectionProbeMode.Custom;
        p.boxProjection = true;
        p.size = size;
        p.center = boxCentre - capture;
        p.blendDistance = 1f;
        p.resolution = 128;
        p.hdr = true;
        p.nearClipPlane = 0.1f;
        p.farClipPlane = 150f;
        probes.Add(p);
    }

    // ------------------------------------------------------------------ materials

    static Material mBlockGrey, mBlockCream, mFloor, mConcrete, mBrick, mRoof, mTarmac, mGrass, mDirt, mYard, mTrack, mPaving;
    static Material mLineWhite, mLineYellow, mSteelYellow, mSteelGrey, mDoorGreen, mStainless, mGlass, mGlassFrosted, mTile;
    static Material mWood, mLaminate, mCurtain, mMattress, mChainLink, mNet, mRazor, mCrate, mBinGreen, mBinGrey, mVanWhite;
    static Material mRubber, mPipe, mBoxFile, mBoard, mPaint, mSignWhite, mSignRed, mSignBlue, mSignYellow, mBlack;
    static Material mScreen, mTube, mBulb, mLens, mBeam, mSearchBeam, mFabric;
    static readonly HashSet<Material> noShadow = new HashSet<Material>(), nonSolid = new HashSet<Material>();

    static void CreateMaterials()
    {
        Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_{n}.png");
        var block = T("Block_Albedo"); var blockN = T("Block_Height");
        var conc = T("Concrete_Albedo"); var brick = T("Brick_Albedo"); var brickN = T("Brick_Height");
        var tarmac = T("Tarmac_Albedo"); var grass = T("Grass_Albedo"); var dirt = T("Dirt_Albedo"); var yard = T("Yard_Albedo");
        var paint = T("SteelPaint_Albedo"); var tile = T("Tile_Albedo"); var tileN = T("Tile_Height"); var chain = T("ChainLink_Albedo");
        var net = T("Net_Albedo");

        mBlockGrey = Lit("M_BR_BlockGrey", new Color(0.84f, 0.85f, 0.86f), 1f, 0f, block, blockN, 0.6f, 1.6f);
        mBlockCream = Lit("M_BR_BlockCream", new Color(0.93f, 0.88f, 0.74f), 1f, 0f, block, blockN, 0.6f, 1.6f);
        mFloor = Lit("M_BR_PolishedConcrete", new Color(0.62f, 0.62f, 0.6f), 1f, 0f, conc, null, 0, 4f);
        mConcrete = Lit("M_BR_Concrete", new Color(0.55f, 0.55f, 0.54f), 0.45f, 0f, conc, null, 0, 4f);
        mPaving = Lit("M_BR_Paving", new Color(0.48f, 0.48f, 0.47f), 0.5f, 0f, conc, null, 0, 3f);
        mBrick = Lit("M_BR_BrickPale", Color.white, 1f, 0f, brick, brickN, 0.8f, 1.8f);
        mRoof = Lit("M_BR_RoofGrey", new Color(0.3f, 0.31f, 0.33f), 0.35f, 0f, conc, null, 0, 6f);
        mTarmac = Lit("M_BR_TarmacWet", Color.white, 1f, 0f, tarmac, null, 0, 6f);
        mGrass = Lit("M_BR_Grass", Color.white, 0.25f, 0f, grass, null, 0, 3f, smoothFromAlpha: false);
        mDirt = Lit("M_BR_Dirt", Color.white, 0.2f, 0f, dirt, null, 0, 4f, smoothFromAlpha: false);
        mYard = Lit("M_BR_YardGround", Color.white, 0.2f, 0f, yard, null, 0, 20f, smoothFromAlpha: false);
        mTrack = Lit("M_BR_Track", new Color(0.85f, 0.62f, 0.5f), 0.15f, 0f, dirt, null, 0, 3f, smoothFromAlpha: false);
        mLineWhite = Lit("M_BR_LineWhite", new Color(0.88f, 0.88f, 0.86f), 0.35f, 0f, null, null, 0, 1f);
        mLineYellow = Lit("M_BR_LineYellow", new Color(0.92f, 0.74f, 0.1f), 0.35f, 0f, null, null, 0, 1f);
        mSteelYellow = Lit("M_BR_SteelYellow", Color.white, 1f, 0.25f, paint, null, 0, 0.6f);
        mSteelGrey = Lit("M_BR_SteelGrey", new Color(0.46f, 0.47f, 0.48f), 0.5f, 0.5f, null, null, 0, 1f);
        mDoorGreen = Lit("M_BR_DoorGreen", new Color(0.62f, 0.76f, 0.64f), 0.5f, 0.1f, null, null, 0, 1f);
        mStainless = Lit("M_BR_Stainless", new Color(0.78f, 0.79f, 0.8f), 0.82f, 1f, null, null, 0, 1f);
        mTile = Lit("M_BR_TileWhite", new Color(0.92f, 0.93f, 0.93f), 1f, 0f, tile, tileN, 0.5f, 0.6f);
        mWood = Lit("M_BR_Wood", new Color(0.48f, 0.34f, 0.22f), 0.35f, 0f, null, null, 0, 1f);
        mLaminate = Lit("M_BR_Laminate", new Color(0.72f, 0.68f, 0.6f), 0.45f, 0f, null, null, 0, 1f);
        mCurtain = Lit("M_BR_Curtain", new Color(0.55f, 0.7f, 0.76f), 0.15f, 0f, null, null, 0, 1f);
        mMattress = Lit("M_BR_Mattress", new Color(0.26f, 0.38f, 0.52f), 0.2f, 0f, null, null, 0, 1f);
        mFabric = Lit("M_BR_Canvas", new Color(0.55f, 0.57f, 0.6f), 0.15f, 0f, null, null, 0, 1f);
        mRazor = Lit("M_BR_RazorWire", new Color(0.55f, 0.56f, 0.58f), 0.7f, 1f, null, null, 0, 1f);
        mCrate = Lit("M_BR_Crate", new Color(0.56f, 0.44f, 0.28f), 0.25f, 0f, null, null, 0, 1f);
        mBinGreen = Lit("M_BR_BinGreen", new Color(0.18f, 0.33f, 0.2f), 0.4f, 0f, null, null, 0, 1f);
        mBinGrey = Lit("M_BR_BinGrey", new Color(0.3f, 0.3f, 0.32f), 0.4f, 0f, null, null, 0, 1f);
        mVanWhite = Lit("M_BR_VehicleWhite", new Color(0.86f, 0.87f, 0.88f), 0.7f, 0.2f, null, null, 0, 1f);
        mRubber = Lit("M_BR_Rubber", new Color(0.05f, 0.05f, 0.05f), 0.3f, 0f, null, null, 0, 1f);
        mPipe = Lit("M_BR_PipeGreen", new Color(0.42f, 0.5f, 0.44f), 0.5f, 0.4f, null, null, 0, 1f);
        mBoxFile = Lit("M_BR_BoxFile", new Color(0.62f, 0.52f, 0.38f), 0.3f, 0f, null, null, 0, 1f);
        mBoard = Lit("M_BR_ToolBoard", new Color(0.5f, 0.42f, 0.32f), 0.2f, 0f, null, null, 0, 1f);
        mPaint = Lit("M_BR_PaintedOutline", new Color(0.95f, 0.95f, 0.92f), 0.3f, 0f, null, null, 0, 1f);
        mSignWhite = Lit("M_BR_SignWhite", new Color(0.95f, 0.95f, 0.93f), 0.4f, 0f, null, null, 0, 1f);
        mSignRed = Lit("M_BR_SignRed", new Color(0.75f, 0.08f, 0.06f), 0.4f, 0f, null, null, 0, 1f);
        mSignBlue = Lit("M_BR_SignBlue", new Color(0.1f, 0.24f, 0.55f), 0.4f, 0f, null, null, 0, 1f);
        mSignYellow = Lit("M_BR_SignYellow", new Color(0.95f, 0.78f, 0.1f), 0.4f, 0f, null, null, 0, 1f);
        mBlack = Lit("M_BR_Black", new Color(0.04f, 0.04f, 0.045f), 0.4f, 0f, null, null, 0, 1f);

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
        mGlass = Lit("M_BR_Glass", new Color(0.62f, 0.74f, 0.78f, 0.22f), 0.95f, 0f, null, null, 0, 1f, configure: transparent);
        mGlassFrosted = Lit("M_BR_GlassFrosted", new Color(0.88f, 0.9f, 0.92f, 0.78f), 0.55f, 0f, null, null, 0, 1f, configure: transparent);
        mNet = Lit("M_BR_Net", Color.white, 0.25f, 0f, net, null, 0, 0.1f, smoothFromAlpha: false, configure: transparent);
        // Blended rather than alpha-tested: crisp up close, a faint veil at distance (cutout mips go solid).
        mChainLink = Lit("M_BR_ChainLink", new Color(0.72f, 0.73f, 0.74f), 0.55f, 0.6f, chain, null, 0, 0.6f, smoothFromAlpha: false, configure: transparent);

        mScreen = Unlit("M_BR_Screen", new Color(0.25f, 0.42f, 0.55f) * 1.3f);
        mTube = Unlit("M_BR_FluorescentTube", new Color(0.92f, 0.96f, 1f) * 4.5f);
        mBulb = Unlit("M_BR_BulbWarm", new Color(1f, 0.62f, 0.3f) * 5f);
        mLens = Unlit("M_BR_SearchlightLens", new Color(1f, 0.97f, 0.9f) * 14f);

        mBeam = Custom("M_BR_DaylightBeam", "DeathsList/LightBeamBox", m =>
        {
            m.SetColor("_Color", new Color(1f, 0.9f, 0.74f));
            m.SetFloat("_Intensity", 0.055f);
            m.SetFloat("_EdgeSoftness", 0.2f);
            m.SetFloat("_EndBrightness", 0.45f);
        });
        mSearchBeam = Custom("M_BR_SearchlightBeam", "DeathsList/LightShaft", m =>
        {
            m.SetColor("_Color", new Color(0.95f, 0.95f, 0.88f));
            m.SetFloat("_Intensity", 0.02f);
            m.SetFloat("_RTop", SearchBeamR0);
            m.SetFloat("_RBot", SearchBeamR1);
            m.SetFloat("_Length", SearchBeamLen);
            m.SetFloat("_TopFade", 0.01f);
            m.SetFloat("_BottomFalloff", 0.15f);
            m.SetFloat("_EdgeSoftness", 1.4f);
            m.SetFloat("_NearFade", 0.5f);
        });
        textMat = Custom("M_BR_WorldText", "DeathsList/WorldText", m => m.SetTexture("_MainTex", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf").material.mainTexture));

        noShadow.Clear(); nonSolid.Clear();
        foreach (var m in new[] { mGlass, mGlassFrosted, mNet, mTube, mBulb, mLens, mScreen, mLineWhite, mLineYellow }) noShadow.Add(m);
        foreach (var m in new[] { mTube, mBulb, mLens, mScreen, mLineWhite, mLineYellow, mRazor }) nonSolid.Add(m);
        AssetDatabase.SaveAssets();
    }

    static Material SaveMat(Material m)
    {
        string path = $"{MatDir}/{m.name}.mat";
        AssetDatabase.DeleteAsset(path);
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

    /// <summary>Configure before saving: creating the next asset reloads earlier ones from disk.</summary>
    static Material Custom(string name, string shader, System.Action<Material> configure)
    {
        var s = Shader.Find(shader);
        if (s == null) throw new System.Exception($"[Blackridge] Shader '{shader}' not found or failed to compile.");
        var m = new Material(s) { name = name };
        configure(m);
        return SaveMat(m);
    }

    // ------------------------------------------------------------------ procedural textures

    static void GenerateTextures(bool force)
    {
        if (!force && File.Exists($"{TexDir}/T_Net_Albedo.png")) return;
        try
        {
            EditorUtility.DisplayProgressBar("Blackridge", "Textures", 0.1f);
            // Painted concrete block: 4 x 8 blocks per 1.6 m tile, white so materials tint it.
            Tex("Block", 512, (u, v) =>
            {
                float face = Masonry(u, v, 4, 8, 0.004f, 3, out float id);
                float n = CellBlockBuilder.Fbm(u, v, 16, 3, 5);
                float g = Mathf.Lerp(0.93f, 1.02f, n) * Mathf.Lerp(0.96f, 1.02f, id);
                var c = Color.Lerp(new Color(0.78f, 0.78f, 0.77f), Color.white, face) * g;
                return new Color(c.r, c.g, c.b, Mathf.Lerp(0.18f, 0.38f, face));
            }, (u, v) => Masonry(u, v, 4, 8, 0.004f, 3, out _) * 0.6f + 0.2f + 0.05f * CellBlockBuilder.Fbm(u, v, 64, 2, 7), 0.04f);
            // Concrete: mottled, white base; alpha carries a polished sheen.
            Tex("Concrete", 512, (u, v) =>
            {
                float n = CellBlockBuilder.Fbm(u, v, 6, 5, 11);
                float speck = CellBlockBuilder.VNoise(u * 180, v * 180, 180, 180, 12) > 0.86f ? 0.85f : 1f;
                float g = Mathf.Lerp(0.82f, 1.05f, n) * speck;
                return new Color(g, g, g * 0.99f, Mathf.Lerp(0.6f, 0.78f, CellBlockBuilder.Fbm(u, v, 3, 3, 13)));
            });
            // Weathered pale brick, 8 x 24 courses per 1.8 m tile.
            Tex("Brick", 512, (u, v) =>
            {
                float face = Masonry(u, v, 8, 24, 0.003f, 21, out float id);
                float n = CellBlockBuilder.Fbm(u, v, 8, 4, 22);
                float streak = CellBlockBuilder.VNoise(u * 40, v * 3, 40, 3, 23);
                var b = new Color(0.78f, 0.68f, 0.55f) * Mathf.Lerp(0.85f, 1.08f, id) * Mathf.Lerp(0.82f, 1.04f, n) * Mathf.Lerp(1f, 0.86f, streak * streak);
                var c = Color.Lerp(new Color(0.66f, 0.64f, 0.6f), b, face);
                return new Color(c.r, c.g, c.b, Mathf.Lerp(0.12f, 0.3f, streak));
            }, (u, v) => Masonry(u, v, 8, 24, 0.003f, 21, out _) * 0.6f + 0.2f, 0.06f);
            // Wet tarmac with puddles.
            Tex("Tarmac", 512, (u, v) =>
            {
                float n = CellBlockBuilder.Fbm(u, v, 24, 4, 31);
                float p = CellBlockBuilder.Smooth(0.56f, 0.62f, CellBlockBuilder.Fbm(u, v, 3, 4, 32));
                float g = Mathf.Lerp(0.1f, 0.17f, n) * Mathf.Lerp(1f, 0.7f, p);
                return new Color(g, g, g * 1.03f, Mathf.Lerp(0.62f, 0.95f, p));
            });
            Tex("Grass", 256, (u, v) =>
            {
                float n = CellBlockBuilder.Fbm(u, v, 16, 4, 41);
                var c = Color.Lerp(new Color(0.22f, 0.32f, 0.14f), new Color(0.36f, 0.44f, 0.2f), n);
                return new Color(c.r, c.g, c.b, 1);
            });
            Tex("Dirt", 256, (u, v) =>
            {
                float n = CellBlockBuilder.Fbm(u, v, 16, 4, 51);
                var c = Color.Lerp(new Color(0.34f, 0.27f, 0.19f), new Color(0.5f, 0.42f, 0.31f), n);
                return new Color(c.r, c.g, c.b, 1);
            });
            // Exercise yard: worn patchy grass over dirt.
            Tex("Yard", 512, (u, v) =>
            {
                float m = CellBlockBuilder.Smooth(0.42f, 0.6f, CellBlockBuilder.Fbm(u, v, 4, 5, 61));
                float n = CellBlockBuilder.Fbm(u, v, 32, 3, 62);
                var grass = Color.Lerp(new Color(0.24f, 0.32f, 0.15f), new Color(0.38f, 0.43f, 0.22f), n);
                var dirt = Color.Lerp(new Color(0.36f, 0.29f, 0.21f), new Color(0.5f, 0.42f, 0.32f), n);
                var c = Color.Lerp(dirt, grass, m);
                return new Color(c.r, c.g, c.b, 1);
            });
            // Safety-yellow paint worn through to dark steel in patches.
            Tex("SteelPaint", 256, (u, v) =>
            {
                float wear = CellBlockBuilder.Smooth(0.7f, 0.77f, CellBlockBuilder.Fbm(u, v, 16, 4, 71));
                float n = CellBlockBuilder.Fbm(u, v, 32, 2, 72);
                var paint = new Color(0.95f, 0.75f, 0.1f) * Mathf.Lerp(0.86f, 1f, n);
                var c = Color.Lerp(paint, new Color(0.4f, 0.37f, 0.32f), wear * 0.85f);
                return new Color(c.r, c.g, c.b, Mathf.Lerp(0.45f, 0.62f, wear));
            });
            // White wall/floor tile, 4 x 4 per 0.6 m.
            Tex("Tile", 256, (u, v) =>
            {
                float lx = Mathf.Repeat(u * 4, 1), ly = Mathf.Repeat(v * 4, 1);
                float face = CellBlockBuilder.Smooth(0.02f, 0.05f, Mathf.Min(Mathf.Min(lx, 1 - lx), Mathf.Min(ly, 1 - ly)));
                var c = Color.Lerp(new Color(0.62f, 0.63f, 0.62f), Color.white, face);
                return new Color(c.r, c.g, c.b, Mathf.Lerp(0.3f, 0.8f, face));
            }, (u, v) =>
            {
                float lx = Mathf.Repeat(u * 4, 1), ly = Mathf.Repeat(v * 4, 1);
                return CellBlockBuilder.Smooth(0.02f, 0.05f, Mathf.Min(Mathf.Min(lx, 1 - lx), Mathf.Min(ly, 1 - ly)));
            }, 0.03f);
            // Chain-link: 8 x 8 diamonds per 0.6 m tile.
            Tex("ChainLink", 256, (u, v) =>
            {
                float a = Mathf.Abs(Mathf.Repeat((u + v) * 8, 1f) - 0.5f), b = Mathf.Abs(Mathf.Repeat((u - v) * 8, 1f) - 0.5f);
                float wire = Mathf.Max(CellBlockBuilder.Smooth(0.4f, 0.46f, a), CellBlockBuilder.Smooth(0.4f, 0.46f, b));
                return new Color(0.7f, 0.7f, 0.7f, wire);
            });
            Tex("Net", 128, (u, v) =>
            {
                int x = Mathf.FloorToInt(u * 128), y = Mathf.FloorToInt(v * 128);
                bool on = x < 3 || y < 3;
                return new Color(0.75f, 0.75f, 0.72f, on ? 1 : 0);
            });
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static float Masonry(float u, float v, int cols, int rows, float joint, int seed, out float id)
    {
        float fy = v * rows; int row = Mathf.FloorToInt(fy); float ly = fy - row;
        float fx = u * cols + ((row & 1) == 1 ? 0.5f : 0f); int col = Mathf.FloorToInt(fx); float lx = fx - col;
        int cw = ((col % cols) + cols) % cols;
        float edge = Mathf.Min(Mathf.Min(lx, 1 - lx) / cols, Mathf.Min(ly, 1 - ly) / rows);
        id = CellBlockBuilder.Hash(cw, row, seed);
        return CellBlockBuilder.Smooth(joint, joint * 2.2f, edge);
    }

    static void Tex(string name, int res, System.Func<float, float, Color> albedo, System.Func<float, float, float> height = null, float heightScale = 0.05f, bool cutout = false)
    {
        var px = new Color[res * res];
        var hp = height != null ? new Color[res * res] : null;
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float u = (x + 0.5f) / res, v = (y + 0.5f) / res;
                px[y * res + x] = albedo(u, v);
                if (hp != null) { float h = height(u, v); hp[y * res + x] = new Color(h, h, h, 1); }
            }
        WritePng($"T_{name}_Albedo", res, px, false, 0, cutout);
        if (hp != null) WritePng($"T_{name}_Height", res, hp, true, heightScale, false);
    }

    static void WritePng(string name, int res, Color[] px, bool heightToNormal, float heightScale, bool cutout)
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
}
