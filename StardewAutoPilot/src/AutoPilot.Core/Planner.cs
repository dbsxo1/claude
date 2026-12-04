namespace AutoPilot.Core;

/// <summary>
/// Decides the single next step from a snapshot. Stateless: the mod calls <see cref="Decide"/>
/// again after every finished step, and again when the player turns autopilot back on,
/// so manual play in between is simply picked up from the new snapshot.
/// </summary>
public sealed class Planner
{
    private readonly PlannerConfig _c;

    public Planner(PlannerConfig config) => _c = config;

    public PlanStep Decide(GameSnapshot s, Area area)
    {
        if (IsGoalReached(s))
            return new(StepKind.GoalReached, "목표 달성: 도구 전부 목표 단계 + 가방 최대");

        // 1. Work at home first (furnaces), morning and night: it only takes a few minutes.
        if (area == Area.Home)
        {
            var homeStep = DecideFurnaceWork(s);
            if (homeStep != null) return homeStep;
        }

        // 2. Late or exhausted: go home and sleep (the sleep step ships leftover fish).
        if (s.TimeOfDay >= _c.BedTime)
            return new(StepKind.Sleep, "잘 시간");

        // 3. Inventory full of fish: sell.
        if (s.FreeSlots < _c.MinFreeSlots && s.FishValue > 0)
            return Sell(s, "가방이 가득 참");

        // 4. Willy: the fiberglass rod comes first (it is what the fishing income assumes), then bait.
        var gear = DecideFishingGear(s);
        if (gear != null) return gear;

        // 5. Clint.
        var clint = DecideClint(s);
        if (clint != null) return clint;

        // 6. Robin (stone for a furnace).
        if (FurnaceWanted(s) && s.Count(Material.Stone) < _c.FurnaceStone && _c.Robin.IsOpen(s, 20))
        {
            int need = _c.FurnaceStone - s.Count(Material.Stone);
            if (s.Money >= need * _c.StonePrice)
                return new(StepKind.BuyStone, $"화로용 돌 {need}개", Item: Material.Stone, Count: need);
        }

        // 7. Pierre (backpack) once nothing else needs the money.
        var pack = DecideBackpack(s);
        if (pack != null) return pack;

        // 8. Fish until the next shop task opens, or until the evening.
        if (s.Stamina >= _c.MinStaminaToFish && s.TimeOfDay < _c.StopFishingTime)
        {
            // Fish in chunks so the planner gets a chance to visit shops while they are open.
            int until = Math.Min(_c.StopFishingTime, TimeMath.Add(s.TimeOfDay, _c.FishingChunkMinutes));
            if (HasClintWorkToday(s) && s.TimeOfDay < _c.Clint.Open && !IsClosedDay(_c.Clint, s))
                until = Math.Min(until, _c.Clint.Open);
            return new(StepKind.Fish, "돈 벌기", FishingSpot: PickSpot(s), Until: until);
        }

        // 9. Nothing left to do today.
        return new(StepKind.Sleep, s.Stamina < _c.MinStaminaToFish ? "기력 부족" : "낚시 종료 시간");
    }

    // ------------------------------------------------------------------ goal & demand

    public bool IsGoalReached(GameSnapshot s) =>
        s.ToolAtClint == null
        && _c.Tools.All(t => s.ToolLevels.GetValueOrDefault(t) >= _c.TargetToolLevel)
        && s.BackpackSize >= _c.TargetBackpackSize;

    /// <summary>Bars still needed for all remaining upgrades (not counting bars already held or smelting).</summary>
    public int BarDemand(GameSnapshot s, Material bar)
    {
        int level = BarLevel(bar);
        int upgrades = _c.Tools.Count(t =>
            s.ToolLevels.GetValueOrDefault(t) < level && level <= _c.TargetToolLevel);
        return upgrades * _c.BarsPerUpgrade;
    }

    public int BarShort(GameSnapshot s, Material bar)
    {
        int supply = s.Count(bar) + s.Furnaces.Count(f => f.Producing == bar && !f.IsEmpty);
        return Math.Max(0, BarDemand(s, bar) - supply);
    }

    /// <summary>Ore of this kind still to buy (for bars, plus copper for new furnaces).</summary>
    public int OreToBuy(GameSnapshot s, Material ore)
    {
        int need = BarShort(s, BarFor(ore)) * _c.OrePerBar;
        if (ore == Material.CopperOre && FurnaceWanted(s))
            need += _c.FurnaceCopperOre;
        return Math.Max(0, need - s.Count(ore));
    }

    public int CoalToBuy(GameSnapshot s)
    {
        int bars = BarShort(s, Material.CopperBar) + BarShort(s, Material.IronBar) + BarShort(s, Material.GoldBar);
        return Math.Max(0, bars - s.Count(Material.Coal));
    }

    /// <summary>The tool to upgrade next: lowest level first, ties by configured order.</summary>
    public ToolKind? NextUpgrade(GameSnapshot s) =>
        _c.Tools
            .Where(t => t != s.ToolAtClint && s.ToolLevels.GetValueOrDefault(t) < _c.TargetToolLevel)
            .OrderBy(t => s.ToolLevels.GetValueOrDefault(t))
            .ThenBy(t => _c.Tools.IndexOf(t))
            .Cast<ToolKind?>()
            .FirstOrDefault();

    public bool FurnaceWanted(GameSnapshot s) =>
        s.HasFurnaceRecipe
        && s.Furnaces.Count < _c.MaxFurnaces
        && (BarShort(s, Material.CopperBar) + BarShort(s, Material.IronBar)) > s.Furnaces.Count;

    // ------------------------------------------------------------------ steps

    private PlanStep? DecideFurnaceWork(GameSnapshot s)
    {
        for (int i = 0; i < s.Furnaces.Count; i++)
            if (s.Furnaces[i].IsReady)
                return new(StepKind.CollectFurnace, "주괴 꺼내기", FurnaceIndex: i);

        int idle = s.Furnaces.FindIndex(f => f.IsEmpty);
        if (idle >= 0 && s.Count(Material.Coal) > 0)
        {
            // Copper first: every tool needs copper before steel.
            foreach (var bar in new[] { Material.CopperBar, Material.IronBar, Material.GoldBar })
            {
                if (BarShort(s, bar) > 0 && s.Count(OreFor(bar)) >= _c.OrePerBar)
                    return new(StepKind.LoadFurnace, $"{bar} 굽기", Item: OreFor(bar), FurnaceIndex: idle);
            }
        }

        if (FurnaceWanted(s)
            && s.Count(Material.CopperOre) >= _c.FurnaceCopperOre
            && s.Count(Material.Stone) >= _c.FurnaceStone)
            return new(StepKind.PlaceFurnace, "화로 추가 설치");

        return null;
    }

    private PlanStep? DecideClint(GameSnapshot s)
    {
        if (!_c.Clint.IsOpen(s, 10)) return null;

        if (s.ToolAtClint is { } waiting && s.DaysLeftForUpgrade <= 0 && s.FreeSlots > 0)
            return new(StepKind.PickUpTool, $"{waiting} 찾기", Tool: waiting);

        var next = NextUpgrade(s);
        if (s.ToolAtClint == null && next is { } tool)
        {
            int target = s.ToolLevels.GetValueOrDefault(tool) + 1;
            var bar = BarForLevel(target);
            int fee = _c.UpgradeFee[target];
            if (s.Count(bar) >= _c.BarsPerUpgrade)
            {
                if (s.Money >= fee)
                    return new(StepKind.UpgradeTool, $"{tool} → 단계 {target}", Tool: tool);
                if (s.Money + s.FishValue >= fee && _c.Willy.IsOpen(s, 10))
                    return Sell(s, "업그레이드 비용 마련");
            }
        }

        return DecideClintPurchase(s, next);
    }

    private PlanStep? DecideClintPurchase(GameSnapshot s, ToolKind? next)
    {
        // Money we must not spend on ore: the next upgrade fee once its bars are in hand,
        // and the stone for a wanted furnace (more furnaces = faster smelting).
        int reserve = RodWanted(s) ? _c.FiberglassRodPrice : 0;
        if (next is { } tool && s.ToolAtClint == null)
        {
            int target = s.ToolLevels.GetValueOrDefault(tool) + 1;
            if (s.Count(BarForLevel(target)) >= _c.BarsPerUpgrade)
                reserve += _c.UpgradeFee[target];
        }
        if (FurnaceWanted(s))
            reserve += Math.Max(0, _c.FurnaceStone - s.Count(Material.Stone)) * _c.StonePrice;

        // Buy just in time: only ore for the next few upgrades, so money is not locked up in iron
        // while the copper pipeline still waits.
        int copperShort = WindowShort(s, Material.CopperBar);
        int ironShort = WindowShort(s, Material.IronBar);
        int furnaceOre = FurnaceWanted(s) ? _c.FurnaceCopperOre : 0;
        var order = new List<(Material item, int need, int price)>
        {
            (Material.CopperOre, copperShort * _c.OrePerBar + furnaceOre - s.Count(Material.CopperOre), _c.CopperOrePrice),
            (Material.Coal, copperShort + ironShort - s.Count(Material.Coal), _c.CoalPrice),
            (Material.IronOre, ironShort * _c.OrePerBar - s.Count(Material.IronOre), _c.IronOrePrice),
        };

        int budget = s.Money - reserve;
        foreach (var (item, need, price) in order)
        {
            if (need <= 0) continue;

            // Buy in whole batches (one upgrade's worth): every errand costs fishing time.
            int batch = item == Material.Coal ? _c.BarsPerUpgrade : _c.BarsPerUpgrade * _c.OrePerBar;
            int minimum = Math.Min(need, batch);
            int affordable = Math.Min(need, budget / price);
            if (affordable < minimum)
            {
                if (s.FishValue > 0 && s.Money + s.FishValue - reserve >= price * minimum && _c.Willy.IsOpen(s, 10))
                    return Sell(s, $"{item} 살 돈 마련");
                return null; // can't afford the most important item yet; don't spend on less important ones
            }
            return new(StepKind.BuyFromClint, $"{item} {affordable}개 구매", Item: item, Count: affordable);
        }
        return null;
    }

    /// <summary>The upgrades still to do, in the order the planner will do them.</summary>
    public List<(ToolKind tool, int level)> UpcomingUpgrades(GameSnapshot s)
    {
        var list = new List<(ToolKind, int)>();
        for (int lvl = 1; lvl <= _c.TargetToolLevel; lvl++)
            foreach (var t in _c.Tools)
                if (s.ToolLevels.GetValueOrDefault(t) < lvl)
                    list.Add((t, lvl));
        return list;
    }

    /// <summary>Bars of this kind missing for the next <see cref="PlannerConfig.BuyAheadUpgrades"/> upgrades.</summary>
    public int WindowShort(GameSnapshot s, Material bar)
    {
        int level = BarLevel(bar);
        int needed = UpcomingUpgrades(s).Take(_c.BuyAheadUpgrades).Count(u => u.level == level) * _c.BarsPerUpgrade;
        int supply = s.Count(bar) + s.Furnaces.Count(f => f.Producing == bar && !f.IsEmpty);
        return Math.Max(0, needed - supply);
    }

    public bool RodWanted(GameSnapshot s) =>
        s.RodLevel < _c.TargetRodLevel && s.FishingLevel >= _c.FiberglassRodFishingLevel;

    private PlanStep? DecideFishingGear(GameSnapshot s)
    {
        if (!_c.Willy.IsOpen(s, 10)) return null;

        if (RodWanted(s))
        {
            if (s.Money >= _c.FiberglassRodPrice)
                return new(StepKind.BuyRod, "섬유유리 낚싯대 구매");
            if (s.Money + s.FishValue >= _c.FiberglassRodPrice && s.FishValue > 0)
                return Sell(s, "낚싯대 살 돈 마련");
        }

        if (s.RodLevel >= 2 && s.Bait < _c.MinBait)
        {
            int count = Math.Min(_c.BaitStock - s.Bait, s.Money / _c.BaitPrice);
            if (count > 0)
                return new(StepKind.BuyBait, $"미끼 {count}개", Count: count);
        }
        return null;
    }

    private PlanStep? DecideBackpack(GameSnapshot s)
    {
        if (s.BackpackSize >= _c.TargetBackpackSize || !_c.Pierre.IsOpen(s, 10)) return null;
        int price = s.BackpackSize < 24 ? _c.LargePackPrice : _c.DeluxePackPrice;
        if (s.Money - RemainingUpgradeBudget(s) >= price)
            return new(StepKind.BuyBackpack, $"가방 {s.BackpackSize + 12}칸");
        return null;
    }

    /// <summary>Money still needed for fees and ore (backpacks wait until this is covered).</summary>
    public int RemainingUpgradeBudget(GameSnapshot s)
    {
        int fees = 0;
        foreach (var t in _c.Tools)
            for (int lvl = s.ToolLevels.GetValueOrDefault(t) + 1; lvl <= _c.TargetToolLevel; lvl++)
                fees += _c.UpgradeFee[lvl];
        return fees
            + OreToBuy(s, Material.CopperOre) * _c.CopperOrePrice
            + OreToBuy(s, Material.IronOre) * _c.IronOrePrice
            + CoalToBuy(s) * _c.CoalPrice;
    }

    private bool HasClintWorkToday(GameSnapshot s) =>
        (s.ToolAtClint != null && s.DaysLeftForUpgrade <= 0)
        || (s.ToolAtClint == null && NextUpgrade(s) is { } t && s.Count(BarForLevel(s.ToolLevels.GetValueOrDefault(t) + 1)) >= _c.BarsPerUpgrade)
        || OreToBuy(s, Material.CopperOre) + OreToBuy(s, Material.IronOre) + CoalToBuy(s) > 0;

    private PlanStep Sell(GameSnapshot s, string why) =>
        new(StepKind.SellFish, why, UseShippingBin: !_c.Willy.IsOpen(s, 10));

    private string PickSpot(GameSnapshot s)
    {
        bool rain = s.Weather is Weather.Rain or Weather.Storm;
        if (rain && _c.FishingSpots.TryGetValue($"{s.Season}.Rain", out var r)) return r;
        return _c.FishingSpots.TryGetValue(s.Season.ToString(), out var spot) ? spot : "Beach";
    }

    private static bool IsClosedDay(ShopHours h, GameSnapshot s) =>
        h.ClosedWeekdays.Contains(s.DayOfWeek) || h.ClosedDates.Contains($"{s.Season} {s.Day}", StringComparer.OrdinalIgnoreCase);

    private int Price(Material ore) => ore switch
    {
        Material.CopperOre => _c.CopperOrePrice,
        Material.IronOre => _c.IronOrePrice,
        Material.Coal => _c.CoalPrice,
        Material.GoldOre => _c.GoldOrePrice,
        _ => int.MaxValue / 2,
    };

    // ------------------------------------------------------------------ tables

    public static Material BarForLevel(int level) => level switch
    {
        1 => Material.CopperBar,
        2 => Material.IronBar,
        3 => Material.GoldBar,
        _ => throw new ArgumentOutOfRangeException(nameof(level), "iridium is not supported yet"),
    };

    public static int BarLevel(Material bar) => bar switch
    {
        Material.CopperBar => 1,
        Material.IronBar => 2,
        Material.GoldBar => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(bar)),
    };

    public static Material OreFor(Material bar) => bar switch
    {
        Material.CopperBar => Material.CopperOre,
        Material.IronBar => Material.IronOre,
        Material.GoldBar => Material.GoldOre,
        _ => throw new ArgumentOutOfRangeException(nameof(bar)),
    };

    public static Material BarFor(Material ore) => ore switch
    {
        Material.CopperOre => Material.CopperBar,
        Material.IronOre => Material.IronBar,
        Material.GoldOre => Material.GoldBar,
        _ => throw new ArgumentOutOfRangeException(nameof(ore)),
    };
}

/// <summary>Coarse position of the player, enough for the planner.</summary>
public enum Area { Home, Elsewhere }
