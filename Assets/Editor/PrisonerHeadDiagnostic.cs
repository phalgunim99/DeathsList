using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Answers one question with numbers instead of screenshots: is the head turned relative to the body,
/// and if so, does it arrive that way from the FBX or does the Animator do it at runtime?
///
/// Face direction is measured from the head bone to the midpoint of the eye bones, flattened to the
/// horizontal plane. That is the direction the character is actually looking. It is compared against
/// the model root's forward. 0 deg = correct, ~180 deg = head on backwards.
/// Read-only: it changes nothing in the scene or on disk.
/// </summary>
public static class PrisonerHeadDiagnostic
{
    const string ModelPath = "Assets/Characters/Prisoner/Mesh/Prisoner.fbx";

    [MenuItem("Tools/Deaths List/Player/Diagnose Head Orientation")]
    static void Run()
    {
        // A -- straight from the FBX, with nothing driving it. This is the import baseline.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) { Debug.LogError("[Diag] " + ModelPath + " not found."); return; }
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var pa = probe.GetComponent<Animator>();
        if (pa != null) pa.enabled = false;
        Report("A. FBX as imported, no Animator", probe.transform);
        Object.DestroyImmediate(probe);

        // B -- the model actually under the Player in the open scene.
        var pc = Object.FindFirstObjectByType<PlayerController>();
        if (pc == null) { Debug.LogWarning("[Diag] No PlayerController in the open scene."); return; }
        var anim = pc.GetComponentInChildren<Animator>(true);
        if (anim == null) { Debug.LogWarning("[Diag] Player has no Animator."); return; }
        Report(EditorApplication.isPlaying ? "B. Live player, PLAY MODE" : "B. Live player, edit mode",
               anim.transform);

        if (anim.isHuman)
        {
            var h = anim.GetBoneTransform(HumanBodyBones.Head);
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (h != null && hips != null)
                Debug.Log($"[Diag] Avatar mapping -> Head is '{h.name}', Hips is '{hips.name}'. " +
                          $"Head local rotation {h.localRotation.eulerAngles}, " +
                          $"head-vs-hips yaw {Mathf.DeltaAngle(hips.eulerAngles.y, h.eulerAngles.y):0.0} deg.");
        }
    }

    static void Report(string label, Transform root)
    {
        Transform Find(string n) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);

        var head = Find("DEF-spine.006");
        var eyeL = Find("eye.L");
        var eyeR = Find("eye.R");
        if (head == null) { Debug.LogWarning($"[Diag] {label}: no DEF-spine.006 found."); return; }

        Vector3 bodyFwd = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
        string eyeMsg = "eye bones missing";
        if (eyeL != null && eyeR != null)
        {
            Vector3 mid = (eyeL.position + eyeR.position) * 0.5f;
            Vector3 face = Vector3.ProjectOnPlane(mid - head.position, Vector3.up).normalized;
            float yaw = Vector3.SignedAngle(bodyFwd, face, Vector3.up);
            eyeMsg = $"eyes say {yaw:0.0} deg (NOT a verdict: the head joint sits in front of the eyeballs, so this origin is unreliable)";
        }

        // Independent cross-check: the brows sit on the face too.
        string browMsg = "brows not found";
        var brows = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name.Contains("Brows"));
        if (brows != null)
        {
            Vector3 d = Vector3.ProjectOnPlane(brows.bounds.center - head.position, Vector3.up).normalized;
            float yaw = Vector3.SignedAngle(bodyFwd, d, Vector3.up);
            browMsg = $"brows say face is {yaw:0.0} deg off the body ({(Mathf.Abs(yaw) < 25f ? "OK" : "WRONG")})  <-- this is the verdict";
        }

        Debug.Log($"[Diag] {label}\n    {eyeMsg}\n    {browMsg}\n" +
                  $"    head bone world euler {head.eulerAngles}, root world euler {root.eulerAngles}");
    }
}
