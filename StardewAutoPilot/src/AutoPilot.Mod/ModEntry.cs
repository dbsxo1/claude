using AutoPilot.Core;
using AutoPilot.Mod.Executors;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace AutoPilot.Mod;

/// <summary>
/// O = autopilot on/off. While on, the mod asks the planner for the next step, runs it, and repeats.
/// Turning it off stops the current step; turning it back on re-reads the game and plans from there,
/// so anything the player did by hand in between is taken into account.
/// </summary>
public sealed class ModEntry : Mod
{
    private ModConfig _config = new();
    private Planner _planner = null!;
    private Navigator _nav = null!;
    private bool _enabled;
    private StepExecutor? _current;
    private PlanStep? _currentStep;
    private int _failuresInARow;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        _planner = new Planner(_config.Planner);
        _nav = new Navigator(_config);
        if (_config.RecordPlay)
            new Recorder(helper, Monitor, () => _enabled);

        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.GameLoop.DayStarted += (_, _) => { _current = null; _currentStep = null; };
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => SetEnabled(false, null);

        helper.ConsoleCommands.Add("autopilot_mark", "현재 서 있는 자리를 위치로 저장합니다. 예: autopilot_mark Clint", MarkSpot);
        helper.ConsoleCommands.Add("autopilot_mark_furnace", "현재 서 있는 농장 칸을 화로 설치 후보로 저장합니다.", MarkFurnace);
        helper.ConsoleCommands.Add("autopilot_status", "현재 상태와 다음 계획을 보여줍니다.", (_, _) => PrintStatus());
    }

    // ------------------------------------------------------------------ toggle

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady || e.Button != _config.ToggleKey) return;
        Helper.Input.Suppress(e.Button);
        SetEnabled(!_enabled, _enabled ? "자동 모드 일시정지 (직접 조작 가능)" : "자동 모드 시작");
    }

    private void SetEnabled(bool on, string? message)
    {
        if (!on) _current?.Cancel();
        _enabled = on;
        _current = null;
        _currentStep = null;
        _failuresInARow = 0;
        if (message != null && Context.IsWorldReady)
            Game1.addHUDMessage(new HUDMessage(message, HUDMessage.newQuest_type));
        Monitor.Log(message ?? (on ? "on" : "off"), LogLevel.Info);
    }

    // ------------------------------------------------------------------ main loop

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!_enabled || !Context.IsWorldReady) return;

        if (_current == null)
        {
            // Wait for cutscenes, dialogue boxes, warps etc. (the fishing minigame is handled inside its executor).
            if (!Context.IsPlayerFree) return;

            var snapshot = SnapshotReader.Read(_config);
            var area = SnapshotReader.AreaOf(Game1.currentLocation);
            _currentStep = _planner.Decide(snapshot, area);
            if (_config.VerboseLog)
                Monitor.Log($"[{Game1.currentSeason} {Game1.dayOfMonth} {Game1.timeOfDay}] {_currentStep.Kind}: {_currentStep.Reason}", LogLevel.Debug);

            if (_currentStep.Kind == StepKind.GoalReached)
            {
                SetEnabled(false, "🎉 목표 달성! 자동 모드를 끕니다.");
                return;
            }
            _current = Create(_currentStep, snapshot, area);
        }

        var status = _current.Tick();
        if (status == ExecStatus.Done)
        {
            _failuresInARow = 0;
            _current = null;
        }
        else if (status == ExecStatus.Failed)
        {
            _failuresInARow++;
            string error = _current.Error ?? "알 수 없는 오류";
            Monitor.Log($"{_currentStep?.Kind} 실패: {error}", LogLevel.Warn);
            _current = null;
            if (_failuresInARow >= 3)
                SetEnabled(false, $"자동 모드 중지: {_currentStep?.Kind} — {error} (SMAPI 로그 확인)");
        }
    }

    private StepExecutor Create(PlanStep step, GameSnapshot s, Area area)
    {
        var cfg = _config.Planner;
        return step.Kind switch
        {
            StepKind.Fish => new FishingExecutor(_config, Monitor, _nav, Helper.Reflection, step.FishingSpot ?? "Beach", step.Until),
            StepKind.Sleep => area == Area.Home && s.FishValue == 0
                ? new BedExecutor(_config, Monitor, _nav)
                : new SleepExecutor(_config, Monitor, _nav),
            StepKind.SellFish => Act(step.UseShippingBin ? "ShippingBin" : "Willy", () => GameActions.SellFish(step.UseShippingBin)),
            StepKind.PickUpTool => Act("Clint", GameActions.PickUpTool),
            StepKind.UpgradeTool => Act("Clint", () => GameActions.UpgradeTool(step.Tool!.Value, cfg)),
            StepKind.BuyFromClint => Act("Clint", () => GameActions.Buy(step.Item!.Value, step.Count, PriceOf(step.Item!.Value))),
            StepKind.BuyStone => Act("Robin", () => GameActions.Buy(Material.Stone, step.Count, cfg.StonePrice)),
            StepKind.BuyBackpack => Act("Pierre", () => GameActions.BuyBackpack(cfg)),
            StepKind.BuyRod => Act("Willy", () => GameActions.BuyFiberglassRod(cfg)),
            StepKind.BuyBait => Act("Willy", () => GameActions.BuyBait(step.Count, cfg)),
            StepKind.PlaceFurnace => Act("ShippingBin", () => GameActions.PlaceFurnace(_config)),
            StepKind.LoadFurnace => Act("ShippingBin", () => GameActions.LoadFurnace(step.FurnaceIndex, step.Item!.Value)),
            StepKind.CollectFurnace => Act("ShippingBin", () => GameActions.CollectFurnace(step.FurnaceIndex)),
            _ => Act("ShippingBin", () => null),
        };
    }

    private TravelThenAct Act(string spot, Func<string?> action) => new(_config, Monitor, _nav, spot, action);

    private int PriceOf(Material m) => m switch
    {
        Material.CopperOre => _config.Planner.CopperOrePrice,
        Material.IronOre => _config.Planner.IronOrePrice,
        Material.GoldOre => _config.Planner.GoldOrePrice,
        Material.Coal => _config.Planner.CoalPrice,
        _ => throw new ArgumentOutOfRangeException(nameof(m)),
    };

    // ------------------------------------------------------------------ console commands

    private void MarkSpot(string command, string[] args)
    {
        if (!Context.IsWorldReady || args.Length != 1) { Monitor.Log("사용법: autopilot_mark <이름>  (예: Clint, Pierre, Willy, Robin, Bed, ShippingBin, Beach, Town.River)", LogLevel.Info); return; }
        var p = Game1.player;
        _config.Spots[args[0]] = new Spot
        {
            Location = Game1.currentLocation.NameOrUniqueName,
            X = p.TilePoint.X,
            Y = p.TilePoint.Y,
            Facing = p.FacingDirection,
        };
        Helper.WriteConfig(_config);
        Monitor.Log($"저장: {args[0]} = {Game1.currentLocation.NameOrUniqueName} ({p.TilePoint.X}, {p.TilePoint.Y}), 방향 {p.FacingDirection}", LogLevel.Info);
    }

    private void MarkFurnace(string command, string[] args)
    {
        if (!Context.IsWorldReady || Game1.currentLocation is not Farm) { Monitor.Log("농장에서 사용하세요.", LogLevel.Info); return; }
        var t = Game1.player.TilePoint;
        _config.FurnaceTiles.Add($"{t.X},{t.Y}");
        Helper.WriteConfig(_config);
        Monitor.Log($"화로 후보 칸 저장: {t.X},{t.Y} (총 {_config.FurnaceTiles.Count}칸)", LogLevel.Info);
    }

    private void PrintStatus()
    {
        if (!Context.IsWorldReady) { Monitor.Log("게임을 불러온 뒤 사용하세요.", LogLevel.Info); return; }
        var s = SnapshotReader.Read(_config);
        var step = _planner.Decide(s, SnapshotReader.AreaOf(Game1.currentLocation));
        Monitor.Log(
            $"자동 모드: {(_enabled ? "켜짐" : "꺼짐")}\n" +
            $"돈 {s.Money}g, 가방 {s.BackpackSize}칸, 도구 {string.Join(", ", s.ToolLevels.Select(kv => $"{kv.Key}={kv.Value}"))}\n" +
            $"낚시 레벨 {s.FishingLevel}, 낚싯대 단계 {s.RodLevel}, 미끼 {s.Bait}개\n" +
            $"클린트: {(s.ToolAtClint?.ToString() ?? "없음")} ({s.DaysLeftForUpgrade}일 남음), 화로 {s.Furnaces.Count}개, 화로 제작법 {(s.HasFurnaceRecipe ? "있음" : "없음")}\n" +
            $"남은 예산(업그레이드+광석): {_planner.RemainingUpgradeBudget(s)}g\n" +
            $"다음 계획: {step.Kind} — {step.Reason}\n" +
            $"좌표 미설정: {string.Join(", ", _config.Spots.Where(kv => !kv.Value.IsSet).Select(kv => kv.Key))}",
            LogLevel.Info);
    }
}
