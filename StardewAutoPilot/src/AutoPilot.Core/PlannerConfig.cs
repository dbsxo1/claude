namespace AutoPilot.Core;

/// <summary>Opening hours of a shop. All values are editable in config.json because they are not verified in-game yet.</summary>
public sealed class ShopHours
{
    public int Open { get; set; } = 900;
    public int Close { get; set; } = 1600;
    /// <summary>1 = Monday … 7 = Sunday.</summary>
    public List<int> ClosedWeekdays { get; set; } = new();
    /// <summary>Entries like "Spring 13" (festival days).</summary>
    public List<string> ClosedDates { get; set; } = new();

    public bool IsOpen(GameSnapshot s, int minutesOfWorkNeeded = 0)
    {
        if (ClosedWeekdays.Contains(s.DayOfWeek)) return false;
        if (ClosedDates.Contains($"{s.Season} {s.Day}", StringComparer.OrdinalIgnoreCase)) return false;
        return s.TimeOfDay >= Open && TimeMath.Add(s.TimeOfDay, minutesOfWorkNeeded) < Close;
    }
}

/// <summary>
/// Everything the planner needs to know about goals and prices.
/// NOTE: prices and hours are best-known values for 1.6 and MUST be checked in-game.
/// </summary>
public sealed class PlannerConfig
{
    // ---- goal ----
    public int TargetToolLevel { get; set; } = 2;     // 2 = steel
    public int TargetBackpackSize { get; set; } = 36;
    public List<ToolKind> Tools { get; set; } = new() { ToolKind.Hoe, ToolKind.Axe, ToolKind.WateringCan, ToolKind.Pickaxe };

    // ---- Clint: upgrade fees by target level (index 1..4) ----
    public int[] UpgradeFee { get; set; } = { 0, 2000, 5000, 10000, 25000 };
    public int BarsPerUpgrade { get; set; } = 5;

    // ---- Clint shop prices (year 1, unverified) ----
    public int CopperOrePrice { get; set; } = 75;
    public int IronOrePrice { get; set; } = 150;
    public int CoalPrice { get; set; } = 150;
    public int GoldOrePrice { get; set; } = 400;

    // ---- Robin ----
    public int StonePrice { get; set; } = 20;

    // ---- Pierre backpacks ----
    public int LargePackPrice { get; set; } = 2000;    // 12 -> 24
    public int DeluxePackPrice { get; set; } = 10000;  // 24 -> 36

    // ---- smelting / furnace ----
    public int OrePerBar { get; set; } = 5;
    public int MaxFurnaces { get; set; } = 2;
    /// <summary>Buy ore only for this many upcoming upgrades at a time.</summary>
    public int BuyAheadUpgrades { get; set; } = 2;
    public int FurnaceCopperOre { get; set; } = 20;
    public int FurnaceStone { get; set; } = 25;

    // ---- daily routine ----
    public int BedTime { get; set; } = 2500;           // head home at this time (1:00am; passing out is at 2:00am)
    public int StopFishingTime { get; set; } = 2400;
    public int FishingChunkMinutes { get; set; } = 120;
    public float MinStaminaToFish { get; set; } = 15;
    public int MinFreeSlots { get; set; } = 1;

    // ---- Willy: fishing gear (unverified prices) ----
    /// <summary>Rod to own before anything else is bought: 2 = fiberglass (uses bait).</summary>
    public int TargetRodLevel { get; set; } = 2;
    public int FiberglassRodPrice { get; set; } = 1800;
    public int FiberglassRodFishingLevel { get; set; } = 2;
    public int BaitPrice { get; set; } = 5;
    /// <summary>Restock when bait drops below this, buying up to BaitStock.</summary>
    public int MinBait { get; set; } = 30;
    public int BaitStock { get; set; } = 150;

    public ShopHours Clint { get; set; } = new() { Open = 900, Close = 1600, ClosedDates = { "Spring 13", "Spring 24", "Summer 11", "Summer 28" } };
    public ShopHours Pierre { get; set; } = new() { Open = 900, Close = 1700, ClosedWeekdays = { 3 }, ClosedDates = { "Spring 13", "Spring 24", "Summer 11", "Summer 28" } };
    public ShopHours Willy { get; set; } = new() { Open = 900, Close = 1700, ClosedDates = { "Spring 13", "Spring 24", "Summer 11", "Summer 28" } };
    public ShopHours Robin { get; set; } = new() { Open = 900, Close = 1700, ClosedDates = { "Spring 13", "Spring 24", "Summer 11", "Summer 28" } };

    /// <summary>Fishing spot names (keys into the mod's location table) by season; "Rain" variants are used on rainy days.</summary>
    public Dictionary<string, string> FishingSpots { get; set; } = new()
    {
        ["Spring"] = "Beach",
        ["Spring.Rain"] = "Town.River",
        ["Summer"] = "Beach",
        ["Summer.Rain"] = "Beach",
        ["Fall"] = "Beach",
        ["Winter"] = "Beach",
    };
}

public static class TimeMath
{
    /// <summary>Adds minutes to a game time like 1350 (=13:50).</summary>
    public static int Add(int time, int minutes)
    {
        int total = (time / 100) * 60 + time % 100 + minutes;
        return (total / 60) * 100 + total % 60;
    }
}
