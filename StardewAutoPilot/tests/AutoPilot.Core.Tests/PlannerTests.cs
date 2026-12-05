using AutoPilot.Core;
using Xunit;

namespace AutoPilot.Core.Tests;

public class PlannerTests
{
    private readonly PlannerConfig _cfg = new();
    private Planner P => new(_cfg);

    private static GameSnapshot Snap(
        int money = 0, int time = 1000, int day = 2, Season season = Season.Spring,
        Dictionary<Material, int>? mats = null, Dictionary<ToolKind, int>? tools = null,
        ToolKind? atClint = null, int daysLeft = 0, int backpack = 12, int fishValue = 0,
        int freeSlots = 8, bool recipe = true, List<FurnaceState>? furnaces = null) => new()
    {
        Money = money, TimeOfDay = time, Day = day, Season = season,
        Materials = mats ?? new(), BackpackSize = backpack, FishValue = fishValue, FreeSlots = freeSlots,
        ToolLevels = tools ?? new() { [ToolKind.Axe] = 0, [ToolKind.Pickaxe] = 0, [ToolKind.Hoe] = 0, [ToolKind.WateringCan] = 0 },
        ToolAtClint = atClint, DaysLeftForUpgrade = daysLeft, HasFurnaceRecipe = recipe,
        Furnaces = furnaces ?? new() { new(true, false) },
    };

    private static Dictionary<ToolKind, int> AllTools(int level) => new()
    { [ToolKind.Axe] = level, [ToolKind.Pickaxe] = level, [ToolKind.Hoe] = level, [ToolKind.WateringCan] = level };

    [Fact]
    public void Total_demand_matches_the_plan_for_four_steel_tools()
    {
        var s = Snap();
        Assert.Equal(20, P.BarDemand(s, Material.CopperBar));
        Assert.Equal(20, P.BarDemand(s, Material.IronBar));
        Assert.Equal(120, P.OreToBuy(s, Material.CopperOre)); // 100 for bars + 20 for a second furnace
        Assert.Equal(100, P.OreToBuy(s, Material.IronOre));
        Assert.Equal(40, P.CoalToBuy(s));
        Assert.Equal(28_000 + 120 * 75 + 100 * 150 + 40 * 150, P.RemainingUpgradeBudget(s));
    }

    [Fact]
    public void Goal_reached_only_when_tools_are_home_and_backpack_full()
    {
        Assert.Equal(StepKind.GoalReached, P.Decide(Snap(tools: AllTools(2), backpack: 36), Area.Elsewhere).Kind);
        Assert.NotEqual(StepKind.GoalReached, P.Decide(Snap(tools: AllTools(2), backpack: 36, atClint: ToolKind.Axe, daysLeft: 1), Area.Elsewhere).Kind);
        Assert.NotEqual(StepKind.GoalReached, P.Decide(Snap(tools: AllTools(2), backpack: 24), Area.Elsewhere).Kind);
    }

    [Fact]
    public void Buys_copper_ore_first_when_starting_with_money()
    {
        var step = P.Decide(Snap(money: 5000), Area.Elsewhere);
        Assert.Equal(StepKind.BuyFromClint, step.Kind);
        Assert.Equal(Material.CopperOre, step.Item);
    }

    [Fact]
    public void Upgrades_lowest_tool_when_bars_and_fee_are_ready()
    {
        var step = P.Decide(Snap(money: 2500, mats: new() { [Material.CopperBar] = 5 }), Area.Elsewhere);
        Assert.Equal(StepKind.UpgradeTool, step.Kind);
        Assert.Equal(ToolKind.Hoe, step.Tool); // first in configured order
    }

    [Fact]
    public void Steel_waits_until_every_tool_is_copper()
    {
        var tools = AllTools(1); tools[ToolKind.Pickaxe] = 0; tools[ToolKind.Hoe] = 2;
        Assert.Equal(ToolKind.Pickaxe, P.NextUpgrade(Snap(tools: tools)));
    }

    [Fact]
    public void Keeps_upgrade_fee_instead_of_spending_it_on_ore()
    {
        // Bars for the hoe are ready but money is short of the fee: must not buy ore with it.
        var step = P.Decide(Snap(money: 1500, mats: new() { [Material.CopperBar] = 5 }), Area.Elsewhere);
        Assert.NotEqual(StepKind.BuyFromClint, step.Kind);
    }

    [Fact]
    public void Picks_up_finished_tool()
    {
        var step = P.Decide(Snap(atClint: ToolKind.Hoe, daysLeft: 0, tools: new() { [ToolKind.Hoe] = 1 }), Area.Elsewhere);
        Assert.Equal(StepKind.PickUpTool, step.Kind);
    }

    [Fact]
    public void Clint_is_skipped_on_festival_day_and_after_hours()
    {
        var festival = P.Decide(Snap(money: 5000, day: 13), Area.Elsewhere);
        Assert.NotEqual(StepKind.BuyFromClint, festival.Kind);
        var late = P.Decide(Snap(money: 5000, time: 1700), Area.Elsewhere);
        Assert.NotEqual(StepKind.BuyFromClint, late.Kind);
    }

    [Fact]
    public void Furnace_work_happens_at_home_before_sleeping()
    {
        var mats = new Dictionary<Material, int> { [Material.CopperOre] = 10, [Material.Coal] = 2 };
        var step = P.Decide(Snap(time: 2400, mats: mats), Area.Home);
        Assert.Equal(StepKind.LoadFurnace, step.Kind);
        Assert.Equal(Material.CopperOre, step.Item);

        var away = P.Decide(Snap(time: 2400, mats: mats), Area.Elsewhere);
        Assert.Equal(StepKind.Sleep, away.Kind);
    }

    [Fact]
    public void Backpack_waits_until_upgrades_are_paid_for()
    {
        Assert.NotEqual(StepKind.BuyBackpack, P.Decide(Snap(money: 3000, time: 1630), Area.Elsewhere).Kind);
        var rich = P.Decide(Snap(money: 3000, time: 1630, tools: AllTools(2)), Area.Elsewhere);
        Assert.Equal(StepKind.BuyBackpack, rich.Kind);
    }

    [Fact]
    public void Sells_fish_when_bag_is_full()
    {
        var step = P.Decide(Snap(freeSlots: 0, fishValue: 800), Area.Elsewhere);
        Assert.Equal(StepKind.SellFish, step.Kind);
    }

    [Fact]
    public void Fishes_until_Clint_opens_when_there_is_Clint_work()
    {
        var step = P.Decide(Snap(time: 730, money: 0), Area.Elsewhere);
        Assert.Equal(StepKind.Fish, step.Kind);
        Assert.Equal(900, step.Until);
    }

    [Fact]
    public void Buys_fiberglass_rod_before_ore_once_fishing_level_allows()
    {
        var s = new GameSnapshot { Money = 2500, TimeOfDay = 1000, Day = 2, FishingLevel = 2, RodLevel = 0, HasFurnaceRecipe = true };
        Assert.Equal(StepKind.BuyRod, P.Decide(s, Area.Elsewhere).Kind);

        var tooLow = new GameSnapshot { Money = 2500, TimeOfDay = 1000, Day = 2, FishingLevel = 1, RodLevel = 0 };
        Assert.NotEqual(StepKind.BuyRod, P.Decide(tooLow, Area.Elsewhere).Kind);
    }

    [Fact]
    public void Ore_spending_keeps_money_for_the_rod()
    {
        // Willy closed, Clint open: must not spend the rod money on ore.
        _cfg.Willy.ClosedWeekdays.Add(2);
        var s = new GameSnapshot { Money = 1900, TimeOfDay = 1000, Day = 2, FishingLevel = 2, RodLevel = 0, HasFurnaceRecipe = true };
        var step = P.Decide(s, Area.Elsewhere);
        Assert.False(step.Kind == StepKind.BuyFromClint && step.Count * 75 > 100, $"spent rod money: {step}");
    }

    [Fact]
    public void Restocks_bait_with_fiberglass_rod()
    {
        var s = new GameSnapshot { Money = 3000, TimeOfDay = 1000, Day = 2, FishingLevel = 3, RodLevel = 2, Bait = 5 };
        var step = P.Decide(s, Area.Elsewhere);
        Assert.Equal(StepKind.BuyBait, step.Kind);
        Assert.Equal(145, step.Count);
    }

    [Fact]
    public void Shop_rules_from_the_wiki()
    {
        // Spring 6 is a Saturday: Willy closed unless it rains.
        Assert.False(_cfg.Willy.IsOpen(new GameSnapshot { Day = 6, TimeOfDay = 1000 }));
        Assert.True(_cfg.Willy.IsOpen(new GameSnapshot { Day = 6, TimeOfDay = 1000, Weather = Weather.Rain }));
        // Spring 5 is a Friday: Robin closes at 4pm.
        Assert.True(_cfg.Robin.IsOpen(new GameSnapshot { Day = 5, TimeOfDay = 1500 }));
        Assert.False(_cfg.Robin.IsOpen(new GameSnapshot { Day = 5, TimeOfDay = 1600 }));
        // Pierre closed on Wednesdays (Spring 3).
        Assert.False(_cfg.Pierre.IsOpen(new GameSnapshot { Day = 3, TimeOfDay = 1000 }));
        // Moonlight Jellies (Summer 28): Clint open, Willy closed.
        Assert.True(_cfg.Clint.IsOpen(new GameSnapshot { Season = Season.Summer, Day = 28, TimeOfDay = 1000 }));
        Assert.False(_cfg.Willy.IsOpen(new GameSnapshot { Season = Season.Summer, Day = 28, TimeOfDay = 1000 }));
    }
}
