using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Settles whether the prisoner skeleton is mirrored, by measuring it the same way as a
/// known-good Unity humanoid from the npc_casual_set_00 pack and comparing the signs.
/// No coordinate-convention argument required: if the two rigs disagree, ours is mirrored.
/// Read-only.
/// </summary>
public static class HandednessCheck
{
    const string Ours = "Assets/Characters/Prisoner/Mesh/Prisoner.fbx";
    const string Reference = "Assets/npc_casual_set_00/Mesh/npc_hmn_01f.fbx";

    [MenuItem("Tools/Deaths List/Player/Compare Handedness With Reference Rig")]
    static void Run()
    {
        var a = Measure(Ours, "OURS      ");
        var b = Measure(Reference, "REFERENCE ");
        if (a == 0f || b == 0f) { Debug.LogWarning("[Hand] Could not measure both rigs."); return; }

        bool mirrored = Mathf.Sign(a) != Mathf.Sign(b);
        Debug.Log(mirrored
            ? "[Hand] VERDICT: left/right are TRANSPOSED relative to the reference rig.\n" +
              "       The bones named .L sit on the character's right side, so the avatar computes\n" +
              "       body-forward as backward and spins the skeleton 180 deg.\n" +
              "       NOW CHECK THE CHEST STENCIL '28473' IN THE SCENE VIEW, FROM THE FRONT:\n" +
              "         reads correctly  -> labels only. Swap Left<->Right in the humanoid mapping.\n" +
              "                             This moves no geometry; it only relabels bones.\n" +
              "         reads in reverse -> the mesh is genuinely mirrored and must be fixed in Blender."
            : "[Hand] VERDICT: left/right match the reference rig, so the 180 deg flip\n" +
              "       has some other cause and swapping the mapping would make things worse.");
    }

    /// <summary>Returns how far the left hand sits along the model's +X, relative to the right hand.</summary>
    static float Measure(string path, string label)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning($"[Hand] {label} not found at {path}"); return 0f; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var anim = go.GetComponent<Animator>();
        if (anim != null) anim.enabled = false;

        float side = 0f;
        try
        {
            if (anim == null || !anim.isHuman) { Debug.LogWarning($"[Hand] {label} has no humanoid avatar."); return 0f; }
            var hips  = anim.GetBoneTransform(HumanBodyBones.Hips);
            var handL = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var handR = anim.GetBoneTransform(HumanBodyBones.RightHand);
            var footL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            var head  = anim.GetBoneTransform(HumanBodyBones.Head);
            if (hips == null || handL == null || handR == null) { Debug.LogWarning($"[Hand] {label} missing hand bones."); return 0f; }

            side = Vector3.Dot(handL.position - handR.position, go.transform.right);
            Debug.Log($"[Hand] {label} bone '{handL.name}' -> LeftHand\n" +
                      $"    left hand  x = {handL.position.x:+0.000;-0.000}\n" +
                      $"    right hand x = {handR.position.x:+0.000;-0.000}\n" +
                      $"    left foot  x = {(footL != null ? footL.position.x.ToString("+0.000;-0.000") : "n/a")}\n" +
                      $"    head y     = {(head != null ? head.position.y.ToString("0.000") : "n/a")}\n" +
                      $"    (leftHand - rightHand) along model +X = {side:+0.000;-0.000}");
        }
        finally { Object.DestroyImmediate(go); }
        return side;
    }
}
