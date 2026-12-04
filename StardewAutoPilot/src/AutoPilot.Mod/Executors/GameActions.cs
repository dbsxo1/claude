using AutoPilot.Core;
using Microsoft.Xna.Framework;
using StardewValley;
using SObject = StardewValley.Object;

namespace AutoPilot.Mod.Executors;

/// <summary>
/// Instant actions done once the farmer stands in the right place. They mirror what the shop or
/// machine would do (money, items, tool upgrade state). Each returns an error message or null.
/// UNTESTED IN-GAME: every call here needs checking during the first live test.
/// </summary>
public static class GameActions
{
    private static Farmer P => Game1.player;

    public static string? Buy(Material item, int count, int unitPrice)
    {
        int cost = count * unitPrice;
        if (P.Money < cost) return $"돈 부족 ({P.Money}g < {cost}g)";
        var stack = ItemRegistry.Create(GameIds.Items[item], count);
        if (!P.couldInventoryAcceptThisItem(stack)) return "가방에 자리가 없음";
        P.Money -= cost;
        P.addItemToInventoryBool(stack);
        return null;
    }

    public static string? BuyFiberglassRod(PlannerConfig cfg)
    {
        if (P.Money < cfg.FiberglassRodPrice) return "돈 부족";
        string? id = GameIds.FiberglassRod.FirstOrDefault(ItemRegistry.Exists);
        if (id == null) return "섬유유리 낚싯대 아이템 ID를 찾지 못함 (GameIds.FiberglassRod 확인 필요)";
        var rod = ItemRegistry.Create(id);
        if (!P.couldInventoryAcceptThisItem(rod)) return "가방에 자리가 없음";
        P.Money -= cfg.FiberglassRodPrice;
        P.addItemToInventoryBool(rod);
        return null;
    }

    public static string? BuyBait(int count, PlannerConfig cfg)
    {
        int cost = count * cfg.BaitPrice;
        if (P.Money < cost) return "돈 부족";
        var bait = ItemRegistry.Create(GameIds.Bait, count);
        if (!P.couldInventoryAcceptThisItem(bait)) return "가방에 자리가 없음";
        P.Money -= cost;
        P.addItemToInventoryBool(bait);
        return null;
    }

    /// <summary>Put bait from the inventory onto the rod if it has room. (Tool.attach behaviour unverified.)</summary>
    public static void AttachBait(StardewValley.Tools.FishingRod rod)
    {
        if (rod.attachments.Count == 0) return; // bamboo pole: no bait slot
        var current = rod.attachments[0];
        if (current != null && current.Stack >= current.maximumStackSize()) return;
        if (P.Items.FirstOrDefault(i => i?.QualifiedItemId == GameIds.Bait) is not SObject bait) return;

        P.removeItemFromInventory(bait);
        var leftover = rod.attach(bait);
        if (leftover != null) P.addItemToInventoryBool(leftover);
    }

    public static string? UpgradeTool(ToolKind kind, PlannerConfig cfg)
    {
        if (P.toolBeingUpgraded.Value != null) return "이미 클린트에게 맡긴 도구가 있음";
        var old = SnapshotReader.FindTool(kind);
        if (old == null) return $"{kind} 를 가방에서 찾지 못함";

        int level = old.UpgradeLevel + 1;
        var bar = Planner.BarForLevel(level);
        int fee = cfg.UpgradeFee[level];
        if (P.Money < fee) return $"업그레이드 비용 부족 ({fee}g)";
        if (P.Items.CountId(GameIds.Items[bar]) < cfg.BarsPerUpgrade) return $"{bar} 부족";

        var upgraded = ItemRegistry.Create<Tool>(GameIds.Tool(kind, level));
        upgraded.UpgradeFrom(old); // keeps enchantments etc. (1.6 API — verify)

        P.Money -= fee;
        P.Items.ReduceId(GameIds.Items[bar], cfg.BarsPerUpgrade);
        P.removeItemFromInventory(old);
        P.toolBeingUpgraded.Value = upgraded;
        P.daysLeftForToolUpgrade.Value = 2;
        return null;
    }

    public static string? PickUpTool()
    {
        var tool = P.toolBeingUpgraded.Value;
        if (tool == null) return "찾을 도구가 없음";
        if (P.daysLeftForToolUpgrade.Value > 0) return "아직 작업 중";
        if (!P.addItemToInventoryBool(tool)) return "가방에 자리가 없음";
        P.toolBeingUpgraded.Value = null;
        return null;
    }

    public static string? BuyBackpack(PlannerConfig cfg)
    {
        int price = P.MaxItems < 24 ? cfg.LargePackPrice : cfg.DeluxePackPrice;
        if (P.Money < price) return "돈 부족";
        if (P.MaxItems >= 36) return "이미 최대";
        P.Money -= price;
        P.increaseBackpackSize(12);
        return null;
    }

    /// <summary>Sell every fish in the inventory: instantly (Willy) or into the shipping bin (paid overnight).</summary>
    public static string? SellFish(bool shippingBin)
    {
        var fish = P.Items.Where(i => i is SObject o && o.Category == SObject.FishCategory).ToList();
        foreach (var item in fish)
        {
            if (shippingBin)
                Game1.getFarm().getShippingBin(P).Add(item);
            else
                P.Money += ((SObject)item).sellToStorePrice() * item.Stack;
            P.removeItemFromInventory(item);
        }
        return null;
    }

    public static string? PlaceFurnace(ModConfig config)
    {
        var cfg = config.Planner;
        if (P.Items.CountId(GameIds.Items[Material.CopperOre]) < cfg.FurnaceCopperOre) return "구리 광석 부족";
        if (P.Items.CountId(GameIds.Items[Material.Stone]) < cfg.FurnaceStone) return "돌 부족";

        var farm = Game1.getFarm();
        foreach (var entry in config.FurnaceTiles)
        {
            var parts = entry.Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y)) continue;
            var tile = new Vector2(x, y);
            if (!farm.CanItemBePlacedHere(tile)) continue;

            var furnace = ItemRegistry.Create<SObject>(GameIds.Furnace);
            if (!furnace.placementAction(farm, x * Game1.tileSize, y * Game1.tileSize, P)) continue;

            P.Items.ReduceId(GameIds.Items[Material.CopperOre], cfg.FurnaceCopperOre);
            P.Items.ReduceId(GameIds.Items[Material.Stone], cfg.FurnaceStone);
            return null;
        }
        return "화로를 놓을 빈 칸이 없습니다. 농장의 빈 칸에 서서 'autopilot_mark_furnace' 를 입력해 주세요.";
    }

    public static string? LoadFurnace(int index, Material ore)
    {
        var furnaces = SnapshotReader.Furnaces();
        if (index < 0 || index >= furnaces.Count) return "화로 번호가 바뀜";
        var furnace = furnaces[index];
        if (furnace.heldObject.Value != null) return "화로가 비어 있지 않음";

        string id = GameIds.Items[ore];
        var stack = P.Items.FirstOrDefault(i => i?.QualifiedItemId == id);
        if (stack == null) return $"{ore} 없음";

        int before = P.Items.CountId(id);
        if (!furnace.performObjectDropInAction(stack, false, P)) return "화로가 광석을 받지 않음 (석탄 확인)";

        // Depending on the game version the machine may or may not consume the input itself.
        int consumed = before - P.Items.CountId(id);
        if (consumed == 0) P.Items.ReduceId(id, 5);
        return null;
    }

    public static string? CollectFurnace(int index)
    {
        var furnaces = SnapshotReader.Furnaces();
        if (index < 0 || index >= furnaces.Count) return "화로 번호가 바뀜";
        var furnace = furnaces[index];
        if (!furnace.readyForHarvest.Value) return "아직 완성 안 됨";
        furnace.checkForAction(P);
        return null;
    }
}
