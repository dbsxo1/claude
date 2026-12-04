using AutoPilot.Core;
using Season = AutoPilot.Core.Season;
using StardewValley;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace AutoPilot.Mod;

/// <summary>Reads the live game into a <see cref="GameSnapshot"/> for the planner.</summary>
public static class SnapshotReader
{
    public static GameSnapshot Read(ModConfig config)
    {
        var p = Game1.player;

        var levels = new Dictionary<ToolKind, int>();
        foreach (ToolKind kind in Enum.GetValues<ToolKind>())
            levels[kind] = FindTool(kind)?.UpgradeLevel ?? 0;

        ToolKind? atClint = null;
        if (p.toolBeingUpgraded.Value is Tool upgrading && KindOf(upgrading) is { } k)
        {
            atClint = k;
            levels[k] = upgrading.UpgradeLevel; // already the new level
        }

        var mats = new Dictionary<Material, int>();
        foreach (var (mat, id) in GameIds.Items)
            mats[mat] = p.Items.CountId(id);

        int fishValue = 0;
        foreach (var item in p.Items)
            if (item is SObject o && o.Category == SObject.FishCategory)
                fishValue += o.sellToStorePrice() * o.Stack;

        return new GameSnapshot
        {
            Year = Game1.year,
            Season = (AutoPilot.Core.Season)(int)Game1.season,
            Day = Game1.dayOfMonth,
            TimeOfDay = Game1.timeOfDay,
            Weather = Game1.isRaining ? (Game1.isLightning ? Weather.Storm : Weather.Rain) : Weather.Sun,
            Money = p.Money,
            Stamina = p.Stamina,
            MaxStamina = p.MaxStamina,
            BackpackSize = p.MaxItems,
            FreeSlots = p.freeSpotsInInventory(),
            ToolLevels = levels,
            ToolAtClint = atClint,
            DaysLeftForUpgrade = p.daysLeftForToolUpgrade.Value,
            Materials = mats,
            FishValue = fishValue,
            HasFurnaceRecipe = p.craftingRecipes.ContainsKey("Furnace"),
            FishingLevel = p.FishingLevel,
            RodLevel = BestRod()?.UpgradeLevel ?? 0,
            Bait = p.Items.CountId(GameIds.Bait) + (BestRod()?.attachments.FirstOrDefault()?.Stack ?? 0),
            Furnaces = Furnaces().Select(f => new FurnaceState(
                IsEmpty: f.heldObject.Value == null,
                IsReady: f.heldObject.Value != null && f.readyForHarvest.Value,
                Producing: f.heldObject.Value is { } held ? BarOf(held.QualifiedItemId) : null)).ToList(),
        };
    }

    public static Area AreaOf(GameLocation? location) =>
        location is StardewValley.Locations.FarmHouse || location is Farm ? Area.Home : Area.Elsewhere;

    /// <summary>All furnaces on the farm, in a stable order (so FurnaceIndex stays valid between snapshot and action).</summary>
    public static List<SObject> Furnaces() =>
        Game1.getFarm().objects.Values
            .Where(o => o.QualifiedItemId == GameIds.Furnace)
            .OrderBy(o => o.TileLocation.X).ThenBy(o => o.TileLocation.Y)
            .ToList();

    /// <summary>The best fishing rod in the inventory.</summary>
    public static FishingRod? BestRod() =>
        Game1.player.Items.OfType<FishingRod>().OrderByDescending(r => r.UpgradeLevel).FirstOrDefault();

    public static Tool? FindTool(ToolKind kind) => Game1.player.Items.OfType<Tool>().FirstOrDefault(t => KindOf(t) == kind);

    public static ToolKind? KindOf(Tool tool) => tool switch
    {
        Axe => ToolKind.Axe,
        Pickaxe => ToolKind.Pickaxe,
        Hoe => ToolKind.Hoe,
        WateringCan => ToolKind.WateringCan,
        _ => null,
    };

    private static Material? BarOf(string qualifiedId) =>
        GameIds.Items.Where(kv => kv.Value == qualifiedId).Select(kv => (Material?)kv.Key).FirstOrDefault();
}
