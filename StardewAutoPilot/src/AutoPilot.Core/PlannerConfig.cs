namespace AutoPilot.Core;

/// <summary>Opening hours of a shop (defaults from the Stardew Valley wiki, 1.6, Year 1, Community Center not restored).</summary>
public sealed class ShopHours
{
    public int Open { get; set; } = 900;
    public int Close { get; set; } = 1600;
    /// <summary>1 = Monday … 7 = Sunday.</summary>
    public List<int> ClosedWeekdays { get; set; } = new();
    /// <summary>Weekdays the shop is closed unless it rains (Willy: Saturday, Robin: Tuesday).</summary>
    public List<int> ClosedWeekdaysUnlessRain { get; set; } = new();
    /// <summary>Weekday → earlier closing time (Robin closes at 4pm on Friday).</summary>
    public Dictionary<int, int> EarlyClose { get; set; } = new();
    /// <summary>Entries like "Spring 13" (festival days).</summary>
    public List<string> ClosedDates { get; set; } = new();

    public bool IsOpen(GameSnapshot s, int minutesOfWorkNeeded = 0) =>
        IsOpenToday(s) && s.TimeOfDay >= Open && TimeMath.Add(s.TimeOfDay, minutesOfWorkNeeded) < CloseOn(s);

    public bool IsOpenToday(GameSnapshot s)
    {
        if (ClosedWeekdays.Contains(s.DayOfWeek)) return false;
        bool rain = s.Weather is Weather.Rain or Weather.Storm;
        if (!rain && ClosedWeekdaysUnlessRain.Contains(s.DayOfWeek)) return false;
        return !ClosedDates.Contains($"{s.Season} {s.Day}", StringComparer.OrdinalIgnoreCase);
    }

    public int CloseOn(GameSnapshot s) => EarlyClose.TryGetValue(s.DayOfWeek, out var t) ? t : Close;
}

/// <summary>
/// Everything the planner needs to know about goals and prices.
/// Prices, hours and festival closures: Stardew Valley wiki (1.6), checked 2026-12-05 —
/// Blacksmith, Fish_Shop, Carpenter's_Shop, Pierre's_General_Store, Furnace, Festivals pages.
/// Year 1 prices; Clint's ore and Robin's stone cost more from Year 2.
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

    // ---- Clint shop prices (wiki, Year 1) ----
    public int CopperOrePrice { get; set; } = 75;
    public int IronOrePrice { get; set; } = 150;
    public int CoalPrice { get; set; } = 150;
    public int GoldOrePrice { get; set; } = 400;

    // ---- Robin (wiki, Year 1) ----
    public int StonePrice { get; set; } = 20;

    // ---- Pierre backpacks (wiki) ----
    public int LargePackPrice { get; set; } = 2000;    // 12 -> 24
    public int DeluxePackPrice { get; set; } = 10000;  // 24 -> 36

    // ---- smelting / furnace (wiki: 5 ore + 1 coal per bar; furnace = 20 copper ore + 25 stone) ----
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

    // ---- Willy: fishing gear (wiki) ----
    /// <summary>Rod to own before anything else is bought: 2 = fiberglass (uses bait).</summary>
    public int TargetRodLevel { get; set; } = 2;
    public int FiberglassRodPrice { get; set; } = 1800;
    public int FiberglassRodFishingLevel { get; set; } = 2;
    public int BaitPrice { get; set; } = 5;          // needs fishing level 2
    /// <summary>Restock when bait drops below this, buying up to BaitStock.</summary>
    public int MinBait { get; set; } = 30;
    public int BaitStock { get; set; } = 150;

    // Festival days with shops locked (festival starts before 7pm): Egg Festival (Spring 13), Flower Dance (Spring 24), Luau (Summer 11).
    // Dance of the Moonlight Jellies (Summer 28, 10pm): Clint and Pierre stay open, Willy and Robin are closed per the wiki.
    // Desert Festival (Spring 15-17) and Trout Derby (Summer 20-21): shops open as normal.
    public ShopHours Clint { get; set; } = new() { Open = 900, Close = 1600, ClosedDates = { "Spring 13", "Spring 24", "Summer 11" } };
    public ShopHours Pierre { get; set; } = new() { Open = 900, Close = 1700, ClosedWeekdays = { 3 }, ClosedDates = { "Spring 13", "Spring 24", "Summer 11" } };
    public ShopHours Willy { get; set; } = new() { Open = 900, Close = 1700, ClosedWeekdaysUnlessRain = { 6 }, ClosedDates = { "Spring 1", "Spring 13", "Spring 24", "Summer 11", "Summer 28" } };
    public ShopHours Robin { get; set; } = new() { Open = 900, Close = 1700, ClosedWeekdaysUnlessRain = { 2 }, EarlyClose = { [5] = 1600 }, ClosedDates = { "Spring 13", "Spring 24", "Summer 11", "Summer 18", "Summer 28" } };

    /// <summary>Fishing spot names (keys into the mod's location table) by season; "Rain" variants are used on rainy days.</summary>
    public Dictionary<string, string> FishingSpots { get; set; } = new()
    {
        ["Spring"] = "Lake",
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
