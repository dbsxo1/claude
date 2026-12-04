namespace AutoPilot.Core;

public enum ToolKind { Axe, Pickaxe, Hoe, WateringCan }

public enum Season { Spring, Summer, Fall, Winter }

public enum Weather { Sun, Rain, Storm, Other }

/// <summary>Things the planner cares about counting in the player's inventory.</summary>
public enum Material { CopperOre, IronOre, GoldOre, Coal, CopperBar, IronBar, GoldBar, Stone }

/// <summary>One furnace placed on the farm.</summary>
public sealed record FurnaceState(bool IsEmpty, bool IsReady, Material? Producing = null);

/// <summary>
/// A read-only picture of the game at one moment. The mod builds this from the live game;
/// tests build it by hand. The planner never touches the game directly.
/// </summary>
public sealed class GameSnapshot
{
    public int Year { get; init; } = 1;
    public Season Season { get; init; } = Season.Spring;
    public int Day { get; init; } = 1;              // 1..28
    public int TimeOfDay { get; init; } = 600;      // 600..2600, game format (1330 = 1:30pm)
    public Weather Weather { get; init; } = Weather.Sun;

    public int Money { get; init; }
    public float Stamina { get; init; } = 270;
    public float MaxStamina { get; init; } = 270;

    public int BackpackSize { get; init; } = 12;
    public int FreeSlots { get; init; } = 8;

    /// <summary>0 basic, 1 copper, 2 steel, 3 gold, 4 iridium. A tool at Clint's is reported with its new level.</summary>
    public Dictionary<ToolKind, int> ToolLevels { get; init; } = new()
    {
        [ToolKind.Axe] = 0, [ToolKind.Pickaxe] = 0, [ToolKind.Hoe] = 0, [ToolKind.WateringCan] = 0,
    };

    public ToolKind? ToolAtClint { get; init; }
    public int DaysLeftForUpgrade { get; init; }

    public Dictionary<Material, int> Materials { get; init; } = new();

    /// <summary>Total sell value of fish in the inventory (what selling them all would give).</summary>
    public int FishValue { get; init; }

    public bool HasFurnaceRecipe { get; init; }

    public int FishingLevel { get; init; }
    /// <summary>Best rod owned: 0 bamboo, 1 training, 2 fiberglass, 3 iridium (FishingRod.UpgradeLevel).</summary>
    public int RodLevel { get; init; }
    /// <summary>Bait in the inventory plus bait attached to the rod.</summary>
    public int Bait { get; init; }
    public List<FurnaceState> Furnaces { get; init; } = new();

    public int Count(Material m) => Materials.TryGetValue(m, out var n) ? n : 0;

    /// <summary>Day of week where 1 = Monday … 7 = Sunday (Stardew weeks always start on day 1).</summary>
    public int DayOfWeek => ((Day - 1) % 7) + 1;
}

public enum StepKind
{
    GoalReached,
    Sleep,          // ship anything left and go to bed
    PickUpTool,     // collect finished tool from Clint
    UpgradeTool,    // hand a tool to Clint
    CollectFurnace,
    LoadFurnace,
    PlaceFurnace,   // craft a furnace from ore + stone and put it on the farm
    BuyFromClint,   // ore or coal
    BuyStone,       // from Robin
    BuyBackpack,
    BuyRod,         // fiberglass rod from Willy
    BuyBait,
    SellFish,       // at Willy's (instant cash) or the shipping bin
    Fish,
    Wait,           // nothing useful possible right now (e.g. before shops open)
}

/// <summary>The single next thing to do. After it finishes the mod asks the planner again.</summary>
public sealed record PlanStep(
    StepKind Kind,
    string Reason,
    ToolKind? Tool = null,
    Material? Item = null,
    int Count = 0,
    int FurnaceIndex = -1,
    bool UseShippingBin = false,
    string? FishingSpot = null,
    int Until = 0);
