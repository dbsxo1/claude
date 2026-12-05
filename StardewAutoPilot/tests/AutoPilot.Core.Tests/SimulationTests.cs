using AutoPilot.Core;
using Xunit;
using Xunit.Abstractions;

namespace AutoPilot.Core.Tests;

/// <summary>
/// "Imagined" playthrough: a very rough fake world that applies the planner's steps
/// (fixed fishing income, fixed travel time, 2-day upgrades, furnaces) so we can see
/// whether the plan as a whole reaches the goal in time. Numbers are assumptions, not game data.
/// </summary>
public class SimulationTests
{
    private readonly ITestOutputHelper _out;
    public SimulationTests(ITestOutputHelper output) => _out = output;

    private sealed class World
    {
        public int Day = 1; public Season Season = Season.Spring; public int Time = 600;
        public int Money = 500; public float Stamina = 270; public int Backpack = 12; public int UsedSlots = 4;
        public Dictionary<ToolKind, int> Tools = new() { [ToolKind.Axe] = 0, [ToolKind.Pickaxe] = 0, [ToolKind.Hoe] = 0, [ToolKind.WateringCan] = 0 };
        public ToolKind? AtClint; public int DaysLeft;
        public Dictionary<Material, int> Mats = new();
        public int FishValue; public int Shipped; public bool Recipe; public bool GotCopperOre;
        public int Rod; public int Bait; public int FishingXp;
        /// <summary>Level as the shops see it: Willy offers level-2 gear the day after the level is reached (wiki: letter next day).</summary>
        public int ShopLevel;
        public int Level => FishingMath.LevelFor(FishingXp);
        public List<(Material? bar, int readyAt)> Furnaces = new();
        public Area Area = Area.Home;
        public int Absolute => (int)Season * 28 + Day;

        public GameSnapshot Snap() => new()
        {
            Day = Day, Season = Season, TimeOfDay = Time, Money = Money, Stamina = Stamina,
            BackpackSize = Backpack, FreeSlots = Backpack - UsedSlots, ToolLevels = new(Tools),
            ToolAtClint = AtClint, DaysLeftForUpgrade = DaysLeft, Materials = new(Mats), FishValue = FishValue,
            HasFurnaceRecipe = Recipe, RodLevel = Rod, Bait = Bait, FishingLevel = ShopLevel,
            Furnaces = Furnaces.Select(f => new FurnaceState(f.bar == null, f.bar != null && Abs(f.readyAt) <= AbsNow, f.bar)).ToList(),
        };

        // minutes since day start for ready checks; overnight is handled in Sleep
        public int AbsNow => (Time / 100) * 60 + Time % 100;
        public static int Abs(int t) => (t / 100) * 60 + t % 100;
        public void Add(Material m, int n) => Mats[m] = Mats.GetValueOrDefault(m) + n;
        public void Pass(int minutes) => Time = TimeMath.Add(Time, minutes);
    }

    [Theory]
    // Fishing model built from wiki mechanics (Fishing page):
    //  - bite time is random between 0.6 s and (30 - 0.25 x level) s; bait halves both ends
    //  - 10 game minutes = 7 real seconds
    //  - XP per catch = (quality + 1) x 3 + difficulty / 3; levels at 100 / 380 / 770 / 1300 / 2150 XP
    // Still assumed (measure with the mod's recorder): overheadSec = cast + minigame + holding the fish, in real seconds;
    // average fish = normal quality, difficulty 30 (13 XP); 1 bait per catch; 4 stamina per catch.
    // fullDayIncome calibrates the value of one fish: it is what 20 h of fishing earns with a fiberglass rod and bait at level 3.
    [InlineData(4000, 30, 15)]
    [InlineData(4000, 30, 25)]
    [InlineData(4000, 60, 15)]
    [InlineData(4000, 60, 25)]
    [InlineData(3000, 30, 15)]
    [InlineData(3000, 60, 25)]
    public void Reaches_goal_with_fishing_only(int fullDayIncome, int travel, int overheadSec)
    {
        var cfg = new PlannerConfig();
        var planner = new Planner(cfg);
        var w = new World();
        double catchesPerDayRef = 20 * 60 / FishingMath.GameMinutesPerCatch(level: 3, bait: true, overheadSec);
        int valuePerFish = (int)(fullDayIncome / catchesPerDayRef);
        double catchProgress = 0;
        int catches = 0, baitUsed = 0, fishedMinutes = 0;
        int? rodDay = null, level2Day = null;
        int? doneOn = null;

        for (int guard = 0; guard < 20_000 && w.Absolute <= 56; guard++)
        {
            var step = planner.Decide(w.Snap(), w.Area);
            if (step.Kind is not (StepKind.Fish or StepKind.Sleep))
                _out.WriteLine($"{w.Season} {w.Day} {w.Time:0000} {w.Money,6}g  {step.Kind} {step.Reason}");

            switch (step.Kind)
            {
                case StepKind.GoalReached:
                    doneOn = w.Absolute;
                    guard = int.MaxValue - 1;
                    break;

                case StepKind.Fish:
                    if (w.Area == Area.Home) w.Pass(travel); // walk from the farm to the water
                    w.Area = Area.Elsewhere;
                    while (w.Time < step.Until && w.Stamina >= cfg.MinStaminaToFish && w.Backpack - w.UsedSlots >= cfg.MinFreeSlots)
                    {
                        w.Pass(10); fishedMinutes += 10;
                        bool baited = w.Rod >= 2 && w.Bait > 0;
                        catchProgress += 10 / FishingMath.GameMinutesPerCatch(w.Level, baited, overheadSec);
                        while (catchProgress >= 1)
                        {
                            catchProgress -= 1; catches++;
                            w.FishingXp += 13; w.Stamina -= 4; w.FishValue += valuePerFish;
                            if (w.Rod >= 2 && w.Bait > 0) { w.Bait--; baitUsed++; }
                            if (catches % 8 == 0) w.UsedSlots++; // a new kind of fish now and then takes a slot
                        }
                    }
                    break;

                case StepKind.SellFish:
                    if (step.UseShippingBin) { w.Shipped += w.FishValue; w.Area = Area.Home; }
                    else w.Money += w.FishValue;
                    w.FishValue = 0; w.UsedSlots = 4; w.Pass(travel);
                    break;

                case StepKind.BuyFromClint:
                    w.Money -= step.Count * step.Item switch { Material.CopperOre => cfg.CopperOrePrice, Material.IronOre => cfg.IronOrePrice, _ => cfg.CoalPrice };
                    w.Add(step.Item!.Value, step.Count);
                    if (step.Item == Material.CopperOre) w.GotCopperOre = true;
                    w.Area = Area.Elsewhere; w.Pass(travel);
                    break;

                case StepKind.BuyStone:
                    w.Money -= step.Count * cfg.StonePrice; w.Add(Material.Stone, step.Count); w.Area = Area.Elsewhere; w.Pass(travel);
                    break;

                case StepKind.UpgradeTool:
                {
                    var t = step.Tool!.Value; int lvl = w.Tools[t] + 1;
                    w.Money -= cfg.UpgradeFee[lvl]; w.Add(Planner.BarForLevel(lvl), -5);
                    w.Tools[t] = lvl; w.AtClint = t; w.DaysLeft = 2; w.Area = Area.Elsewhere; w.Pass(travel);
                    break;
                }

                case StepKind.PickUpTool:
                    w.AtClint = null; w.Area = Area.Elsewhere; w.Pass(travel);
                    break;

                case StepKind.BuyRod:
                    w.Money -= cfg.FiberglassRodPrice; w.Rod = 2; rodDay = w.Absolute; w.Pass(travel);
                    break;

                case StepKind.BuyBait:
                    w.Money -= step.Count * cfg.BaitPrice; w.Bait += step.Count; w.Pass(travel);
                    break;

                case StepKind.BuyBackpack:
                    w.Money -= w.Backpack < 24 ? cfg.LargePackPrice : cfg.DeluxePackPrice; w.Backpack += 12; w.Pass(travel);
                    break;

                case StepKind.PlaceFurnace:
                    w.Add(Material.CopperOre, -cfg.FurnaceCopperOre); w.Add(Material.Stone, -cfg.FurnaceStone);
                    w.Furnaces.Add((null, 0)); w.Pass(10);
                    break;

                case StepKind.LoadFurnace:
                {
                    var bar = Planner.BarFor(step.Item!.Value);
                    w.Add(step.Item.Value, -5); w.Add(Material.Coal, -1);
                    int ready = TimeMath.Add(w.Time, bar == Material.CopperBar ? 30 : 120);
                    w.Furnaces[step.FurnaceIndex] = (bar, ready); w.Pass(5);
                    break;
                }

                case StepKind.CollectFurnace:
                    w.Add(w.Furnaces[step.FurnaceIndex].bar!.Value, 1); w.Furnaces[step.FurnaceIndex] = (null, 0); w.Pass(5);
                    break;

                case StepKind.Sleep:
                    if (w.Area != Area.Home) { w.Area = Area.Home; w.Pass(travel); break; } // walk home, then re-plan (furnaces)
                    w.Shipped += w.FishValue; w.FishValue = 0; w.UsedSlots = 4;
                    w.Money += w.Shipped; w.Shipped = 0;
                    if (w.AtClint != null && w.DaysLeft > 0) w.DaysLeft--;
                    for (int i = 0; i < w.Furnaces.Count; i++) if (w.Furnaces[i].bar != null) w.Furnaces[i] = (w.Furnaces[i].bar, 0);
                    if (w.GotCopperOre) w.Recipe = true; // assumption: Clint's letter arrives the next morning
                    w.ShopLevel = w.Level; // gear unlocked by a level shows up the next day
                    if (level2Day == null && w.Level >= 2) level2Day = w.Absolute;
                    w.Day++; w.Time = 600; w.Stamina = 270;
                    if (w.Day > 28) { w.Day = 1; w.Season = w.Season + 1; }
                    break;

                default:
                    w.Pass(10);
                    break;
            }
        }

        int days = doneOn ?? w.Absolute;
        _out.WriteLine(doneOn is { } d ? $"완료: {(d <= 28 ? $"봄 {d}일" : $"여름 {d - 28}일")}" : "미완료");
        _out.WriteLine($"물고기 1마리 평균 {valuePerFish}g, 대나무 낚싯대 하루 종일 수입(레벨 0) {(int)(20 * 60 / FishingMath.GameMinutesPerCatch(0, false, overheadSec) * valuePerFish)}g");
        _out.WriteLine($"낚시 레벨 2: 봄 {level2Day}일 / 섬유유리 낚싯대: {(rodDay is { } rd ? $"봄 {rd}일" : "못 삼")} / 최종 레벨 {w.Level}");
        _out.WriteLine($"잡은 물고기 {catches}마리, 미끼 {baitUsed}개 (하루 평균 {baitUsed / (double)days:0})");
        _out.WriteLine($"하루 평균 낚시 {fishedMinutes / 60.0 / days:0.0}시간 (최대 20시간)");
        Assert.NotNull(doneOn);
        Assert.True(doneOn <= 28 + 28, $"finished on day {doneOn}, later than the end of summer");
    }
}

/// <summary>Fishing timing from the wiki's bite-time rules.</summary>
public static class FishingMath
{
    private static readonly int[] LevelXp = { 100, 380, 770, 1300, 2150, 3300, 4800, 6900, 10000, 15000 };

    public static int LevelFor(int xp) => LevelXp.Count(t => xp >= t);

    /// <summary>Average game minutes from one cast to the next catch.</summary>
    public static double GameMinutesPerCatch(int level, bool bait, int overheadSec)
    {
        double min = 0.6, max = 30 - 0.25 * level;
        if (bait) { min = Math.Max(0.5, min * 0.5); max *= 0.5; }
        double realSeconds = (min + max) / 2 + overheadSec;
        return realSeconds * 10 / 7.0;
    }
}
