using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A checkpoint on disk: every flag, the scene, and where the player stood.</summary>
[Serializable]
public class CheckpointData
{
    public int version = 1;
    public string scene;
    public bool hasPlayerPose;
    public Vector3 playerPosition;
    public float playerYaw;
    public string savedAt;
    public GameStateData state;
}

/// <summary>
/// Saves the whole game state (all flags, scene and player position) to disk, and restarts from it: the flags
/// are put back exactly as they were at the checkpoint, the checkpoint's scene is loaded and the player is
/// placed where they stood. Flags set after the checkpoint are lost on restart.
/// Scenes must be in the Build Profiles scene list to be loaded.
/// </summary>
public static class Checkpoint
{
    public static string FilePath => Path.Combine(Application.persistentDataPath, "checkpoint.json");
    public static bool Exists => File.Exists(FilePath);

    public static event Action<CheckpointData> Saved;
    public static event Action<CheckpointData> Restored;

    public static CheckpointData Save()
    {
        if (GameState.Instance == null) { Debug.LogWarning("[Checkpoint] No GameState; nothing saved."); return null; }
        var data = new CheckpointData
        {
            scene = SceneManager.GetActiveScene().path,
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            state = GameState.Instance.Capture(),
        };
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            data.hasPlayerPose = true;
            data.playerPosition = player.transform.position;
            data.playerYaw = player.transform.eulerAngles.y;
        }

        // Write to a temporary file first so a crash mid-write never leaves a half-written checkpoint.
        string tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
        if (File.Exists(FilePath)) File.Delete(FilePath);
        File.Move(tmp, FilePath);
        Debug.Log($"[Checkpoint] Saved in {data.scene} to {FilePath}");
        Saved?.Invoke(data);
        return data;
    }

    /// <summary>Reads the checkpoint file without applying it. Null if there is none or it is unreadable.</summary>
    public static CheckpointData Read()
    {
        if (!Exists) return null;
        try { return JsonUtility.FromJson<CheckpointData>(File.ReadAllText(FilePath)); }
        catch (Exception e) { Debug.LogError($"[Checkpoint] Could not read {FilePath}: {e.Message}"); return null; }
    }

    /// <summary>
    /// Restores the flags from the checkpoint, loads its scene and places the player. With no checkpoint,
    /// resets every flag and reloads the current scene. Returns false if the checkpoint's scene can't be loaded.
    /// </summary>
    public static bool Restart()
    {
        var gs = GameState.Instance;
        if (gs == null) return false;
        var data = Read();
        string scene = data != null ? data.scene : SceneManager.GetActiveScene().path;
        if (SceneUtility.GetBuildIndexByScenePath(scene) < 0)
        {
            Debug.LogError($"[Checkpoint] Can't restart: '{scene}' is not in the build scene list.");
            return false;
        }

        if (data != null) gs.Restore(data.state);
        else gs.ResetToDefaults();
        if (data != null && data.hasPlayerPose) gs.StartCoroutine(PlacePlayerAfterLoad(data));
        SceneManager.LoadScene(scene);
        Debug.Log(data != null ? $"[Checkpoint] Restarting from the checkpoint saved {data.savedAt}" : "[Checkpoint] No checkpoint: restarting the scene with default flags");
        if (data != null) Restored?.Invoke(data);
        return true;
    }

    public static void Delete()
    {
        if (Exists) File.Delete(FilePath);
    }

    private static IEnumerator PlacePlayerAfterLoad(CheckpointData data)
    {
        // Wait for the scene to load and its own Start() spawn logic to run, then put the player back.
        yield return null;
        yield return null;
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player == null) yield break;
        player.Revive(data.playerPosition);
        player.transform.rotation = Quaternion.Euler(0f, data.playerYaw, 0f);
    }
}
