using System;
using UnityEngine;

public enum FlagOp { SetTrue, SetFalse, Increment, SetValue }

/// <summary>
/// A change to one game flag, picked in the Inspector (e.g. "read_laptop: Set True", "margin_count: Increment",
/// "route: Set Value Left"). Lets interactables set flags without code.
/// </summary>
[Serializable]
public struct FlagEffect
{
    public string flag;
    public FlagOp op;
    [Tooltip("Amount for Increment, value for Set Value (the enum value for enum flags).")]
    public int value;

    public void Apply()
    {
        var def = Flags.Find(flag);
        if (def == null) { Debug.LogWarning($"[FlagEffect] Unknown flag '{flag}'."); return; }
        switch (op)
        {
            case FlagOp.SetTrue: GameState.SetRaw(def, 1); break;
            case FlagOp.SetFalse: GameState.SetRaw(def, 0); break;
            case FlagOp.Increment: GameState.SetRaw(def, GameState.Raw(def) + (value == 0 ? 1 : value)); break;
            case FlagOp.SetValue: GameState.SetRaw(def, value); break;
        }
    }
}
