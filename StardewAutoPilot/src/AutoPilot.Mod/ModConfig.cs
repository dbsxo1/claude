using AutoPilot.Core;
using StardewModdingAPI;

namespace AutoPilot.Mod;

/// <summary>A place the farmer is sent to. X/Y &lt; 0 means "not set yet": use the autopilot_mark command.</summary>
public sealed class Spot
{
    public string Location { get; set; } = "";
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
    /// <summary>0 up, 1 right, 2 down, 3 left (for fishing: face the water).</summary>
    public int Facing { get; set; } = 2;

    public bool IsSet => X >= 0 && Y >= 0 && Location.Length > 0;
}

public sealed class ModConfig
{
    public SButton ToggleKey { get; set; } = SButton.O;

    /// <summary>
    /// "Teleport": jump straight to each spot (works now, takes no game time).
    /// "Walk" is planned for a later version.
    /// </summary>
    public string TravelMode { get; set; } = "Teleport";

    /// <summary>
    /// Where to stand for each job. Coordinates are NOT filled in on purpose: they have not been checked in the game.
    /// Stand on the spot in-game and run e.g. "autopilot_mark Clint" in the SMAPI console to record it.
    /// </summary>
    public Dictionary<string, Spot> Spots { get; set; } = new()
    {
        ["Clint"] = new() { Location = "Blacksmith" },
        ["Pierre"] = new() { Location = "SeedShop" },
        ["Willy"] = new() { Location = "FishShop" },
        ["Robin"] = new() { Location = "ScienceHouse" },
        ["Bed"] = new() { Location = "FarmHouse" },
        ["ShippingBin"] = new() { Location = "Farm" },
        ["Beach"] = new() { Location = "Beach" },
        ["Town.River"] = new() { Location = "Town" },
        ["Lake"] = new() { Location = "Mountain" },
    };

    /// <summary>Free farm tiles where new furnaces may be placed, e.g. "64,15". Fill in with autopilot_mark_furnace.</summary>
    public List<string> FurnaceTiles { get; set; } = new();

    public PlannerConfig Planner { get; set; } = new();

    public bool VerboseLog { get; set; } = true;

    /// <summary>Write casts/trips/days CSV files to the mod's "records" folder, also during manual play.</summary>
    public bool RecordPlay { get; set; } = true;
}
