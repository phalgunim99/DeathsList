using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Level 3 junction choice. The design document's values are Left and Right; Unchosen is only the value
/// before Level 3, so the ending logic's "route == Left" can never fire for a player who hasn't chosen yet.
/// </summary>
public enum RouteChoice { Unchosen, Left, Right }

public enum FlagKind { Bool, Counter, Enum }

/// <summary>
/// A named game flag. Every value is stored as an int (bool 0/1, counter, enum value) and saved to disk as
/// readable text ("true", "3", "Left"), so reordering enum members never breaks a save.
/// </summary>
public abstract class FlagDef
{
    public readonly string Id;
    public readonly FlagKind Kind;
    public readonly int Default;
    protected FlagDef(string id, FlagKind kind, int defaultValue) { Id = id; Kind = kind; Default = defaultValue; }

    /// <summary>The enum type for enum flags, otherwise null.</summary>
    public virtual Type EnumType => null;

    public string Format(int value)
    {
        switch (Kind)
        {
            case FlagKind.Bool: return value != 0 ? "true" : "false";
            case FlagKind.Counter: return value.ToString();
            default: return Enum.GetName(EnumType, value) ?? value.ToString();
        }
    }

    public bool TryParse(string text, out int value)
    {
        value = Default;
        switch (Kind)
        {
            case FlagKind.Bool:
                if (!bool.TryParse(text, out bool b)) return false;
                value = b ? 1 : 0; return true;
            case FlagKind.Counter:
                return int.TryParse(text, out value);
            default:
                if (!Enum.IsDefined(EnumType, text)) return false;
                value = Convert.ToInt32(Enum.Parse(EnumType, text)); return true;
        }
    }

    public override string ToString() => Id;
}

public sealed class BoolFlag : FlagDef
{
    public BoolFlag(string id, bool defaultValue = false) : base(id, FlagKind.Bool, defaultValue ? 1 : 0) { }
}

/// <summary>A whole number kept within [Min, Max]: every write, including loading a save, is clamped.</summary>
public sealed class CounterFlag : FlagDef
{
    public readonly int Min, Max;
    public CounterFlag(string id, int defaultValue = 0, int min = int.MinValue, int max = int.MaxValue)
        : base(id, FlagKind.Counter, defaultValue) { Min = min; Max = max; }
    public int Clamp(int value) => Mathf.Clamp(value, Min, Max);
}

public sealed class EnumFlag<T> : FlagDef where T : struct, Enum
{
    public EnumFlag(string id, T defaultValue) : base(id, FlagKind.Enum, Convert.ToInt32(defaultValue)) { }
    public override Type EnumType => typeof(T);
}

/// <summary>
/// Every flag in the game, as specified in the design document's Flags table (docs/GameDesignDocument.md,
/// "Flags"): Yes/No flags are bools, margin_count is a number from 0 to 5, route is Left or Right.
/// Add new flags here and to <see cref="All"/>; the inspector, save files and interactable flag pickers all
/// read from this list.
/// </summary>
public static class Flags
{
    public static readonly BoolFlag ReadLaptop = new BoolFlag("read_laptop");
    /// <summary>Elena's margin notes found in Level 1: five exist, each adds 1.</summary>
    public static readonly CounterFlag MarginCount = new CounterFlag("margin_count", 0, 0, 5);
    public static readonly BoolFlag ReadAllTransferPages = new BoolFlag("read_all_transfer_pages");
    public static readonly BoolFlag OpenedAllCasePages = new BoolFlag("opened_all_case_pages");
    public static readonly BoolFlag Marked847 = new BoolFlag("marked_847");
    public static readonly BoolFlag ToldDekker = new BoolFlag("told_dekker");
    public static readonly EnumFlag<RouteChoice> Route = new EnumFlag<RouteChoice>("route", RouteChoice.Unchosen);
    public static readonly BoolFlag ReadCorranForms = new BoolFlag("read_corran_forms");
    public static readonly BoolFlag ComparedBills = new BoolFlag("compared_bills");
    public static readonly BoolFlag FollowedLedger = new BoolFlag("followed_ledger");
    public static readonly BoolFlag ReadRedFolder = new BoolFlag("read_red_folder");
    public static readonly BoolFlag HasDoorLog = new BoolFlag("has_door_log");
    public static readonly BoolFlag HasMat = new BoolFlag("has_mat");
    public static readonly BoolFlag Tried4Angles = new BoolFlag("tried_4_angles");

    // Blackridge escape beats (EscapeObjectives). Each is set once and never cleared during a run.
    /// <summary>Beat 1: the player got out of the cell house.</summary>
    public static readonly BoolFlag LeftCellHouse = new BoolFlag("left_cell_house");
    /// <summary>Beat 2: the transfer papers from the Records Annex are in the player's Papers.</summary>
    public static readonly BoolFlag HasTransferPapers = new BoolFlag("has_transfer_papers");
    /// <summary>Beat 3: the player reached the gate carrying the papers. The run is over.</summary>
    public static readonly BoolFlag Escaped = new BoolFlag("escaped");

    // Prologue comic.
    /// <summary>Times the player clicked Elena's laptop in panel 06 (each shows panel 07). Never shown.</summary>
    public static readonly CounterFlag PrologueLaptopAttempts = new CounterFlag("prologue_laptop_attempts", 0, 0);

    // Prologue chase: the three sightings (read much later, in the prison). Nothing on screen acknowledges them.
    public static readonly BoolFlag SawLaptopTaken = new BoolFlag("saw_laptop_taken");
    /// <summary>He got a close look at one of them and there was no radio on his chest: no police officer is ever without one.</summary>
    public static readonly BoolFlag SawNoRadio = new BoolFlag("saw_no_radio");
    public static readonly BoolFlag SawCarPlate = new BoolFlag("saw_car_plate");

    // Prologue chase: the flight record, set silently as things happen.
    public static readonly BoolFlag RanAtAll = new BoolFlag("ran_at_all");
    public static readonly BoolFlag VaultedFences = new BoolFlag("vaulted_fences");
    public static readonly BoolFlag KnockedBins = new BoolFlag("knocked_bins");
    public static readonly BoolFlag TriggeredSecurityLight = new BoolFlag("triggered_security_light");
    public static readonly BoolFlag CrossedHighStreet = new BoolFlag("crossed_high_street");
    public static readonly BoolFlag ClimbedScaffolding = new BoolFlag("climbed_scaffolding");
    public static readonly BoolFlag EnteredUnderpass = new BoolFlag("entered_underpass");
    public static readonly BoolFlag CrossedRailwayBridge = new BoolFlag("crossed_railway_bridge");
    public static readonly BoolFlag WentTrackside = new BoolFlag("went_trackside");
    public static readonly BoolFlag HidInBins = new BoolFlag("hid_in_bins");
    /// <summary>Seconds of the four minutes survived (the furthest the clock got), 0 to 240.</summary>
    public static readonly CounterFlag TimeSurvived = new CounterFlag("time_survived", 0, 0, 240);

    public static readonly IReadOnlyList<FlagDef> All = new FlagDef[]
    {
        ReadLaptop, MarginCount, ReadAllTransferPages, OpenedAllCasePages, Marked847, ToldDekker, Route,
        ReadCorranForms, ComparedBills, FollowedLedger, ReadRedFolder, HasDoorLog, HasMat, Tried4Angles,
        LeftCellHouse, HasTransferPapers, Escaped,
        PrologueLaptopAttempts,
        SawLaptopTaken, SawNoRadio, SawCarPlate,
        RanAtAll, VaultedFences, KnockedBins, TriggeredSecurityLight, CrossedHighStreet, ClimbedScaffolding,
        EnteredUnderpass, CrossedRailwayBridge, WentTrackside, HidInBins, TimeSurvived,
    };

    static Dictionary<string, FlagDef> byId;

    /// <summary>The flag with this id, or null.</summary>
    public static FlagDef Find(string id)
    {
        if (byId == null)
        {
            byId = new Dictionary<string, FlagDef>();
            foreach (var f in All) byId.Add(f.Id, f);
        }
        return id != null && byId.TryGetValue(id, out var def) ? def : null;
    }
}
