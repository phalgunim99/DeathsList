using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Full-screen UI (a document, the Papers screen) takes the player's input without pausing the game: while any
/// owner holds the lock the player can't move, crouch, look around or interact with the world, and the cursor
/// is freed for the page. Separate from <see cref="PlayerController.InputEnabled"/>, which the caught state owns.
/// </summary>
public static class InputLock
{
    private static readonly HashSet<object> owners = new HashSet<object>();

    public static bool IsLocked => owners.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => owners.Clear();

    public static void Acquire(object owner)
    {
        if (!owners.Add(owner) || owners.Count > 1) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>Drops every owner (leaving a scene with a page still open). The cursor is left to the next scene.</summary>
    public static void Clear() => owners.Clear();

    public static void Release(object owner)
    {
        if (!owners.Remove(owner) || owners.Count > 0) return;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
