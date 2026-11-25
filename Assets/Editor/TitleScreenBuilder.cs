using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds Assets/Scenes/Title.unity from nothing, every time. Re-runnable; never edit the scene by hand.
///
/// The background is a still, Assets/Art/UI/opening_title.jpeg: a wet terraced street at night, lamps receding,
/// a lone figure, blue light at the end. It fills the screen as COVER (cropped on the longer axis, never
/// stretched) at 108%, and drifts: a push to 112% over 45 s with a 15-unit pan towards the figure, easing back over
/// another 45 s, looping.
///
/// Over it, upper left: "BLACKRIDGE" in sodium orange, then New Game, Continue, Settings,
/// Quit in thin uppercase, on a soft dark scrim that fades out to the right and down. Rain, and a siren streets away
/// passing about every 40 s. Everything fades up from black over 2.5 s. F12 saves a 3840x2160 still
/// (Shift+F12 without the menu).
///
/// Tools > Blackridge > Title Screen > Build Scene. (First time: Import Text Resources, for TextMesh Pro.)
/// </summary>
public static class TitleScreenBuilder
{
    public const string ScenePath = "Assets/Scenes/Title.unity";
    public const string BackdropPath = "Assets/Art/UI/opening_title.jpeg";
    const string Dir = "Assets/Title";
    const string FontDir = Dir + "/Fonts";
    const string UiDir = Dir + "/UI";
    const string ScrimPath = UiDir + "/T_Title_Scrim.png";
    const string FontPath = FontDir + "/Inter-Regular.ttf";
    const string FontAssetPath = FontDir + "/Inter-Regular SDF.asset";
    const string RainClip = "Assets/PrologueChase/Audio/Rain_Bed.wav";
    const string SirenClip = "Assets/PrologueChase/Audio/Siren_TwoTone.wav";
    const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

    /// <summary>
    /// How the backdrop is stored. High-quality compression (BC7) was checked against the source for banding in the
    /// dark sky and shadowed brick (see CheckBackdropBanding); set this from what that check found.
    /// </summary>
    public static bool BackdropUncompressed = false;

    // Where the figure stands in the image (0-1 UV, origin bottom left): the drift pans towards it.
    static readonly Vector2 Figure = new Vector2(0.68f, 0.42f);

    static readonly Color Sodium = new Color(1f, 0.62f, 0.22f);
    static readonly Color Pale = new Color(0.9f, 0.89f, 0.86f);
    static readonly Color Dim = new Color(0.62f, 0.62f, 0.62f);

    // ------------------------------------------------------------------ menu items

    [MenuItem("Tools/Blackridge/Title Screen/Import Text Resources")]
    public static void ImportTextResources()
    {
        if (TmpReady()) { Debug.Log("[TitleScreen] TextMesh Pro resources are already in the project."); return; }
        AssetDatabase.ImportPackage(TmpEssentials, false);
        Debug.Log("[TitleScreen] Imported TextMesh Pro's essential resources. Build the title screen once the import finishes.");
    }

    static bool TmpReady() => AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null;

    [MenuItem("Tools/Blackridge/Title Screen/Build Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[TitleScreen] Exit Play mode first."); return; }
        if (!TmpReady()) { Debug.LogError("[TitleScreen] Run Tools > Blackridge > Title Screen > Import Text Resources first."); return; }
        if (!File.Exists(BackdropPath)) { Debug.LogError($"[TitleScreen] Missing {BackdropPath}."); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isDirty && s.path != ScenePath) { Debug.LogError($"[TitleScreen] '{s.name}' has unsaved changes. Save it first."); return; }
        }
        string previous = SceneManager.GetActiveScene().path;
        foreach (var d in new[] { Dir, FontDir, UiDir }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        var backdrop = ImportBackdrop();
        var font = EnsureMenuFont();
        var scrim = EnsureScrimSprite();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.fog = false;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.skybox = null;

        // Nothing 3D: the camera only clears to black under the UI.
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 0;
        camGo.AddComponent<AudioListener>();

        BuildAudio();
        var canvas = BuildMenu(backdrop, font, scrim);
        var stills = new GameObject("StillCapture").AddComponent<StillCapture>();
        var so = new SerializedObject(stills);
        so.FindProperty("ui").objectReferenceValue = canvas;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[TitleScreen] Built {ScenePath}");
        if (!string.IsNullOrEmpty(previous) && previous != ScenePath) EditorSceneManager.OpenScene(previous);
    }

    // ------------------------------------------------------------------ backdrop

    /// <summary>Max size 4096, no mipmaps, sRGB, clamped, not resized to a power of two; compressed high quality unless that bands.</summary>
    public static Texture2D ImportBackdrop()
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(BackdropPath);
        imp.textureType = TextureImporterType.Default;
        imp.textureShape = TextureImporterShape.Texture2D;
        imp.sRGBTexture = true;
        imp.mipmapEnabled = false;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaSource = TextureImporterAlphaSource.None;
        imp.maxTextureSize = 4096;
        imp.textureCompression = BackdropUncompressed ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        imp.isReadable = false;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(BackdropPath);
    }

    static void BuildAudio()
    {
        var rainClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RainClip);
        if (rainClip != null)
        {
            var rain = new GameObject("RainSound").AddComponent<AudioSource>();
            rain.clip = rainClip; rain.loop = true; rain.playOnAwake = true; rain.volume = 0.35f; rain.spatialBlend = 0f;
        }
        var sirenClip = AssetDatabase.LoadAssetAtPath<AudioClip>(SirenClip);
        if (sirenClip != null)
        {
            var go = new GameObject("DistantSiren");
            var src = go.AddComponent<AudioSource>();
            src.clip = sirenClip; src.playOnAwake = false; src.loop = true; src.volume = 0f; src.spatialBlend = 0f;
            go.AddComponent<AudioLowPassFilter>();
            go.AddComponent<DistantSiren>();
        }
    }

    // ------------------------------------------------------------------ menu

    static Canvas BuildMenu(Texture2D backdrop, TMP_FontAsset menuFont, Sprite scrim)
    {
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();   // the legacy module, like the rest of the game

        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;   // sized by height: an ultrawide screen gets the same text, with more image beside it
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = canvasGo.transform;

        // The image: COVER, at 108%, drifting.
        var bgGo = new GameObject("Backdrop", typeof(RectTransform));
        bgGo.transform.SetParent(root, false);
        var bg = (RectTransform)bgGo.transform;
        bg.anchorMin = bg.anchorMax = new Vector2(0.5f, 0.5f);
        bg.pivot = new Vector2(0.5f, 0.5f);
        var raw = bgGo.AddComponent<RawImage>();
        raw.texture = backdrop;
        raw.raycastTarget = false;
        var fit = bgGo.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)backdrop.width / backdrop.height;
        bg.localScale = Vector3.one * 1.08f;
        var drift = bgGo.AddComponent<TitleBackdropDrift>();
        var dso = new SerializedObject(drift);
        dso.FindProperty("image").objectReferenceValue = bg;
        dso.FindProperty("focus").vector2Value = Figure;
        dso.ApplyModifiedPropertiesWithoutUndo();

        // The scrim: from the left and top edges of the screen, fading to nothing to the right and downwards.
        // Its only edges inside the screen are where it has already faded to zero, so there is never a box.
        var scrimGo = new GameObject("Scrim", typeof(RectTransform));
        scrimGo.transform.SetParent(root, false);
        var srt = (RectTransform)scrimGo.transform;
        srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0f, 1f);
        srt.anchoredPosition = Vector2.zero;
        srt.sizeDelta = new Vector2(1320, 900);
        var simg = scrimGo.AddComponent<Image>();
        simg.sprite = scrim;
        simg.color = new Color(0f, 0f, 0f, 0.86f);
        simg.raycastTarget = false;

        // Title block, upper left over the sky and rooflines.
        var legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        const float x = 150f;
        Label(root, "Title", "BLACKRIDGE", legacy, 104, FontStyle.Normal, Sodium, new Vector2(x - 6f, -110f), new Vector2(1200, 130));

        // No subtitle: the menu sits where "Prologue" was, a clear step below the title.
        var newGame = Item(root, "NewGame", "New Game", menuFont, new Vector2(x, -300));
        var cont = Item(root, "Continue", "Continue", menuFont, new Vector2(x, -356));
        var settings = Item(root, "Settings", "Settings", menuFont, new Vector2(x, -412));
        var quit = Item(root, "Quit", "Quit", menuFont, new Vector2(x, -468));
        foreach (var it in new[] { newGame, cont, settings, quit })
        {
            var n = it.navigation; n.mode = Navigation.Mode.Automatic; n.wrapAround = true; it.navigation = n;
        }
        var status = MenuText(root, "Status", "", menuFont, 18, new Vector2(x, -540), Dim);

        // Black over everything, faded out on load.
        var black = new GameObject("Blackout", typeof(RectTransform));
        black.transform.SetParent(root, false);
        var brt = (RectTransform)black.transform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        var bimg = black.AddComponent<Image>();
        bimg.color = Color.black;
        bimg.raycastTarget = false;
        var group = black.AddComponent<CanvasGroup>();
        group.alpha = 1f; group.blocksRaycasts = false; group.interactable = false;

        var menu = new GameObject("TitleMenu").AddComponent<TitleMenu>();
        var so = new SerializedObject(menu);
        so.FindProperty("newGame").objectReferenceValue = newGame;
        so.FindProperty("continueGame").objectReferenceValue = cont;
        so.FindProperty("settings").objectReferenceValue = settings;
        so.FindProperty("quit").objectReferenceValue = quit;
        so.FindProperty("blackout").objectReferenceValue = group;
        so.FindProperty("fadeSeconds").floatValue = 2.5f;
        so.FindProperty("status").objectReferenceValue = status;
        so.ApplyModifiedPropertiesWithoutUndo();
        return canvas;
    }

    static TitleMenuItem Item(Transform parent, string name, string word, TMP_FontAsset font, Vector2 pos)
    {
        var label = MenuText(parent, name, word, font, 26, pos, Pale);
        var item = label.gameObject.AddComponent<TitleMenuItem>();
        var so = new SerializedObject(item);
        so.FindProperty("label").objectReferenceValue = label;
        // Bright enough to read against the brick at rest; brighter (and wider) when pointed at. One hue throughout.
        so.FindProperty("restColour").colorValue = new Color(Pale.r, Pale.g, Pale.b, 0.82f);
        so.FindProperty("litColour").colorValue = new Color(1f, 1f, 1f, 1f);
        so.FindProperty("unavailableColour").colorValue = new Color(Pale.r, Pale.g, Pale.b, 0.32f);
        so.ApplyModifiedPropertiesWithoutUndo();
        item.targetGraphic = label;
        return item;
    }

    static TextMeshProUGUI MenuText(Transform parent, string name, string text, TMP_FontAsset font, float size, Vector2 pos, Color colour)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(520, 46);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.UpperCase;
        t.characterSpacing = 38f;
        t.color = new Color(colour.r, colour.g, colour.b, 0.82f);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = true;
        return t;
    }

    static Text Label(Transform parent, string name, string text, Font font, int size, FontStyle style, Color color, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAnchor.UpperLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // ------------------------------------------------------------------ assets made once

    /// <summary>
    /// Inter (SIL Open Font License; the licence is copied beside it), as a static TextMesh Pro font asset holding
    /// the characters the menu needs, thinned, with a faint soft shadow so it holds against the brick.
    /// </summary>
    static TMP_FontAsset EnsureMenuFont()
    {
        var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (fa == null)
        {
            string pkg = Path.GetFullPath("Packages/com.unity.dt.app-ui/PackageResources/Fonts/Inter-Regular.ttf");
            if (!File.Exists(FontPath)) File.Copy(pkg, FontPath);
            File.WriteAllText(FontDir + "/Inter-OFL.txt",
                "Inter font\nCopyright (c) 2016 The Inter Project Authors (https://github.com/rsms/inter)\n\n" +
                "This Font Software is licensed under the SIL Open Font License, Version 1.1.\n" +
                "The licence is available with a FAQ at https://openfontlicense.org\n");
            AssetDatabase.ImportAsset(FontPath);
            var src = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            fa = TMP_FontAsset.CreateFontAsset(src, 72, 7, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "Inter-Regular SDF";
            fa.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;'-!?()/&");
            AssetDatabase.CreateAsset(fa, FontAssetPath);
            fa.atlasTexture.name = "Inter-Regular Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            fa.material.name = "Inter-Regular Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
        }
        var m = fa.material;
        m.SetFloat(ShaderUtilities.ID_FaceDilate, -0.12f);   // thin
        m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.55f));
        m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.7f);
        m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.35f);
        EditorUtility.SetDirty(m);
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        return fa;
    }

    /// <summary>
    /// The scrim's shape: full at the top-left corner, easing to nothing across to the right and down to the bottom.
    /// Stored uncompressed, so its long, faint gradient doesn't band.
    /// </summary>
    static Sprite EnsureScrimSprite()
    {
        const int w = 512, h = 384;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;              // 0 at the screen's left edge
                float v = 1f - (y + 0.5f) / h;         // 0 at the screen's top edge
                float across = 1f - Mathf.SmoothStep(0.18f, 1f, u);
                float down = 1f - Mathf.SmoothStep(0.5f, 1f, v);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(across, 1.2f) * down));
            }
        tex.Apply();
        File.WriteAllBytes(ScrimPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(ScrimPath, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(ScrimPath);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;   // without this, no sprite exists and the Image draws a solid box
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(ScrimPath);
    }
}
