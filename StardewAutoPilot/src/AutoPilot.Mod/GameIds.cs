using AutoPilot.Core;

namespace AutoPilot.Mod;

/// <summary>Qualified item IDs (Stardew Valley 1.6). Verify in-game if something is not found.</summary>
public static class GameIds
{
    public const string Furnace = "(BC)13";
    public const string Bait = "(O)685";

    /// <summary>Candidate IDs for the fiberglass rod; the first one the game knows is used (spelling unverified).</summary>
    public static readonly string[] FiberglassRod = { "(T)FiberglassRod", "(T)FiberGlassRod" };

    public static readonly Dictionary<Material, string> Items = new()
    {
        [Material.CopperOre] = "(O)378",
        [Material.IronOre] = "(O)380",
        [Material.GoldOre] = "(O)384",
        [Material.Coal] = "(O)382",
        [Material.CopperBar] = "(O)334",
        [Material.IronBar] = "(O)335",
        [Material.GoldBar] = "(O)336",
        [Material.Stone] = "(O)390",
    };

    /// <summary>Tool item IDs by kind and level (0 basic … 4 iridium).</summary>
    public static string Tool(ToolKind kind, int level)
    {
        string baseName = kind switch
        {
            ToolKind.Axe => "Axe",
            ToolKind.Pickaxe => "Pickaxe",
            ToolKind.Hoe => "Hoe",
            ToolKind.WateringCan => "WateringCan",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        string prefix = level switch { 0 => "", 1 => "Copper", 2 => "Steel", 3 => "Gold", 4 => "Iridium", _ => throw new ArgumentOutOfRangeException(nameof(level)) };
        return $"(T){prefix}{baseName}";
    }
}
