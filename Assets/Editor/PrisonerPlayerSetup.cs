using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Makes Assets/Characters/Prisoner/Mesh/Prisoner.fbx the player model in the Blackridge compound.
/// Safe to re-run: it replaces whatever model sits under the Player (the Starter Assets Armature or a
/// previous Prisoner) and carries the PlayerAnimator's tuned values across.
///
/// Rules this follows:
/// - "Optimize Game Objects" stays OFF. Head, hair, brows, eyes, cuffs and stencils are single-bone
///   skinned meshes; keep the full bone hierarchy so nothing else that relies on it breaks.
/// - The base layer of StarterAssetsThirdPerson.controller keeps IK Pass on, for PlayerAnimator.OnAnimatorIK.
/// - The FBX itself is never re-exported; only importer settings are checked.
///
/// BlackridgeBuilder.BuildPlayer uses <see cref="CreateModel"/> too, so a full compound rebuild keeps the prisoner.
/// </summary>
public static class PrisonerPlayerSetup
{
    public const string ModelPath = "Assets/Characters/Prisoner/Mesh/Prisoner.fbx";
    public const string ControllerPath = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
    const string ScenePath = "Assets/Scenes/HMP_Blackridge_Compound.unity";
    const string ModelName = "Prisoner";
    const uint DefaultRenderingLayers = 3u;   // Exterior | Interior, as BlackridgeBuilder uses

    [MenuItem("Tools/Deaths List/Player/Use Prisoner Model")]
    static void Run()
    {
        try
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var player = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p.gameObject.scene == scene);
            if (player == null) throw new System.Exception($"No PlayerController in {ScenePath}.");

            var model = ReplaceModel(player);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = model;
            Debug.Log($"[Prisoner] {player.name} now uses {ModelPath}. {Report(model)}", model);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Prisoner] Setup failed: " + e.Message);
        }
    }

    /// <summary>
    /// Instantiates the prisoner under <paramref name="parent"/> with its Avatar and the Starter Assets
    /// controller assigned. Validates importer, avatar and controller first. Does not add PlayerAnimator.
    /// </summary>
    public static GameObject CreateModel(Transform parent)
    {
        var avatar = EnsureImport();
        var controller = EnsureIkPass();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        model.name = ModelName;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;

        var anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.avatar = avatar;
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;

        if (anim.GetBoneTransform(HumanBodyBones.Head) == null || anim.GetBoneTransform(HumanBodyBones.Hips) == null)
            throw new System.Exception("Instantiated prisoner has no Hips/Head bone transforms; check the avatar mapping.");
        return model;
    }

    /// <summary>Swaps the model under an existing player, keeping PlayerAnimator settings and placement.</summary>
    static GameObject ReplaceModel(PlayerController player)
    {
        var oldAnimator = player.GetComponentInChildren<PlayerAnimator>(true);
        GameObject old = oldAnimator != null ? oldAnimator.gameObject : null;
        if (old == player.gameObject)
            throw new System.Exception("PlayerAnimator sits on the Player root, not a model child; nothing safe to replace.");

        string animatorJson = oldAnimator != null ? EditorJsonUtility.ToJson(oldAnimator) : null;
        var oldAnim = old != null ? old.GetComponent<Animator>() : null;
        // The interior lights in this compound only illuminate InteriorLayer, so the player must be on
        // both layers or he renders as a black silhouette indoors. Inheriting the old model's mask is
        // not safe: it can carry a single-layer mask, which is how the prisoner ended up unlit.
        var oldRenderer = old != null ? old.GetComponentInChildren<Renderer>(true) : null;
        uint layers = DefaultRenderingLayers | (oldRenderer != null ? oldRenderer.renderingLayerMask : 0u);
        Vector3 pos = old != null ? old.transform.localPosition : Vector3.zero;
        Quaternion rot = old != null ? old.transform.localRotation : Quaternion.identity;
        int sibling = old != null ? old.transform.GetSiblingIndex() : -1;
        var cullingMode = oldAnim != null ? oldAnim.cullingMode : AnimatorCullingMode.AlwaysAnimate;
        var updateMode = oldAnim != null ? oldAnim.updateMode : AnimatorUpdateMode.Normal;

        // Build the new model before touching the old one, so a validation failure leaves the scene as it was.
        var model = CreateModel(player.transform);
        Undo.RegisterCreatedObjectUndo(model, "Use Prisoner Model");
        model.transform.localPosition = pos;
        model.transform.localRotation = rot;
        if (sibling >= 0) model.transform.SetSiblingIndex(sibling);

        var anim = model.GetComponent<Animator>();
        anim.cullingMode = cullingMode;
        anim.updateMode = updateMode;
        PrefabUtility.RecordPrefabInstancePropertyModifications(anim);

        var pa = model.AddComponent<PlayerAnimator>();
        if (animatorJson != null) EditorJsonUtility.FromJsonOverwrite(animatorJson, pa);
        var so = new SerializedObject(pa);
        so.FindProperty("player").objectReferenceValue = player;
        so.ApplyModifiedPropertiesWithoutUndo();

        // The model is a prefab instance of the FBX: a property set from script is only kept as an
        // instance override if it is recorded, otherwise saving the scene drops it back to the FBX
        // default (mask 1, exterior only).
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.renderingLayerMask = layers;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        if (old != null) Undo.DestroyObjectImmediate(old);
        return model;
    }

    /// <summary>Checks the importer is Humanoid with Optimize Game Objects off, and returns the generated Avatar.</summary>
    static Avatar EnsureImport()
    {
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null) throw new System.Exception($"{ModelPath} is missing or not a model.");

        bool reimport = false;
        if (importer.optimizeGameObjects)
        {
            // Never leave it on: it would delete the bones the hair, eyes, brows, cuffs and stencils hang from.
            importer.optimizeGameObjects = false;
            reimport = true;
            Debug.LogWarning("[Prisoner] Optimize Game Objects was on; turned it off.");
        }
        if (importer.animationType != ModelImporterAnimationType.Human)
            throw new System.Exception($"{ModelPath} is not imported as Humanoid (rig is {importer.animationType}). " +
                                       "Not changing it automatically, since that would discard the hand-written bone map.");
        if (reimport) importer.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null) throw new System.Exception($"{ModelPath} produced no Avatar.");
        if (!avatar.isValid || !avatar.isHuman)
            throw new System.Exception($"Avatar '{avatar.name}' is not a valid Humanoid. Open the FBX's Rig tab > Configure to see which bones fail.");
        return avatar;
    }

    /// <summary>Makes sure IK Pass is on for the controller's base layer (needed by PlayerAnimator.OnAnimatorIK).</summary>
    static AnimatorController EnsureIkPass()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) throw new System.Exception($"{ControllerPath} not found.");
        var layers = controller.layers;   // a copy; must be assigned back
        if (layers.Length == 0) throw new System.Exception($"{ControllerPath} has no layers.");
        if (!layers[0].iKPass)
        {
            layers[0].iKPass = true;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            Debug.Log("[Prisoner] Enabled IK Pass on the base layer of StarterAssetsThirdPerson.controller.");
        }
        return controller;
    }

    /// <summary>Summary for the console: height, and whether every skinned part is still bound to its bones.</summary>
    static string Report(GameObject model)
    {
        var anim = model.GetComponent<Animator>();
        var bounds = new Bounds(model.transform.position, Vector3.zero);
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);

        // Every part (body, clothes, and the head/hair/brows/eyes/cuffs/stencils) is a SkinnedMeshRenderer.
        // A part only follows the skeleton if its root bone and every bone it binds to survived import.
        var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var unbound = skinned.Where(s => s.rootBone == null || s.bones.Length == 0 || s.bones.Any(b => b == null))
                             .Select(s => s.name).ToArray();

        string msg = $"Avatar {anim.avatar.name}, {renderers.Length} renderers ({skinned.Length} skinned), height {bounds.size.y:0.00} m.";
        if (bounds.size.y < 1.4f || bounds.size.y > 2.2f)
            Debug.LogWarning($"[Prisoner] Model height is {bounds.size.y:0.00} m, expected about 1.8 m. " +
                             "Check the FBX's Scale Factor / Convert Units, or the rotation of the root.", model);
        if (skinned.Length < renderers.Length)
            Debug.LogWarning($"[Prisoner] {renderers.Length - skinned.Length} renderer(s) are not skinned; expected every part to be a SkinnedMeshRenderer.", model);
        if (unbound.Length > 0)
            Debug.LogWarning($"[Prisoner] Skinned parts missing bones (will not follow the skeleton): {string.Join(", ", unbound)}", model);
        return msg;
    }
}
