using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;

namespace AutoPilot.Mod.Executors;

/// <summary>
/// Goes to a fishing spot and fishes until a time, low stamina or a full bag.
/// Cast → wait for a nibble → hook → play the minigame (keeps the green bar on the fish) → collect.
/// UNTESTED IN-GAME: the casting/hooking calls and BobberBar field names are the parts most likely to need fixes.
/// </summary>
public sealed class FishingExecutor : StepExecutor
{
    private enum Phase { Travel, Cast, Charging, Waiting, Reeling, Holding }

    private readonly Navigator _nav;
    private readonly IReflectionHelper _reflection;
    private readonly string _spot;
    private readonly int _until;
    private Phase _phase = Phase.Travel;
    private int _ticksInPhase;

    // BobberBar track is 568px tall in vanilla.
    private const int TrackHeight = 568;

    public FishingExecutor(ModConfig config, IMonitor monitor, Navigator nav, IReflectionHelper reflection, string spot, int until)
        : base(config, monitor)
    {
        _nav = nav; _reflection = reflection; _spot = spot; _until = until;
    }

    public override ExecStatus Tick()
    {
        _ticksInPhase++;
        var p = Game1.player;

        if (_phase == Phase.Travel)
        {
            var s = _nav.GoTo(_spot, out var err);
            if (s == ExecStatus.Failed) return Fail(err!);
            if (s == ExecStatus.Running) return s;
            if (!EquipRod()) return Fail("낚싯대가 가방에 없습니다.");
            Enter(Phase.Cast);
            return ExecStatus.Running;
        }

        if (Game1.activeClickableMenu is BobberBar bar)
        {
            if (_phase != Phase.Reeling) Enter(Phase.Reeling);
            PlayMinigame(bar);
            return ExecStatus.Running;
        }

        // Treasure chest or other popup after a catch: take what fits, then close.
        if (Game1.activeClickableMenu is ItemGrabMenu grab)
        {
            foreach (var item in grab.ItemsToGrabMenu.actualInventory.ToList())
                if (item != null && p.addItemToInventoryBool(item)) grab.ItemsToGrabMenu.actualInventory.Remove(item);
            Game1.exitActiveMenu();
            return ExecStatus.Running;
        }

        if (p.CurrentTool is not FishingRod rod)
        {
            if (!EquipRod()) return Fail("낚싯대가 가방에 없습니다.");
            return ExecStatus.Running;
        }

        switch (_phase)
        {
            case Phase.Cast:
                if (ShouldStop(out var why)) { Monitor.Log($"낚시 종료: {why}", LogLevel.Trace); return ExecStatus.Done; }
                if (!Context.IsPlayerFree || p.UsingTool) return ExecStatus.Running;
                Game1.pressUseToolButton();
                Enter(Phase.Charging);
                break;

            case Phase.Charging:
                // Hold briefly for a full-power cast, then release.
                rod.castingPower = 1f;
                if (_ticksInPhase > 10)
                {
                    Game1.releaseUseToolButton();
                    Enter(Phase.Waiting);
                }
                break;

            case Phase.Waiting:
                if (rod.isNibbling && !rod.hit && !rod.isReeling && !rod.pullingOutOfWater)
                {
                    Game1.pressUseToolButton(); // hook the fish
                    Enter(Phase.Reeling);
                }
                else if (_ticksInPhase > 60 * 60) // nothing for a minute of real time: recast
                {
                    p.completelyStopAnimatingOrDoingAction();
                    Enter(Phase.Cast);
                }
                break;

            case Phase.Reeling:
                if (rod.fishCaught || rod.showingTreasure) Enter(Phase.Holding);
                else if (!p.UsingTool && _ticksInPhase > 30) Enter(Phase.Cast); // fish escaped
                break;

            case Phase.Holding:
                if (rod.fishCaught && _ticksInPhase > 20)
                    Game1.pressUseToolButton(); // dismiss the "caught" pose
                if (!p.UsingTool && !rod.fishCaught) Enter(Phase.Cast);
                break;
        }
        return ExecStatus.Running;
    }

    public override void Cancel()
    {
        if (Game1.activeClickableMenu is BobberBar) Game1.exitActiveMenu();
        Game1.player.completelyStopAnimatingOrDoingAction();
    }

    private void Enter(Phase phase) { _phase = phase; _ticksInPhase = 0; }

    private bool ShouldStop(out string why)
    {
        var p = Game1.player;
        if (Game1.timeOfDay >= _until) { why = "시간"; return true; }
        if (p.Stamina < Config.Planner.MinStaminaToFish) { why = "기력"; return true; }
        if (p.freeSpotsInInventory() < Config.Planner.MinFreeSlots) { why = "가방 가득"; return true; }
        why = "";
        return false;
    }

    private static bool EquipRod()
    {
        var items = Game1.player.Items;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is FishingRod)
            {
                Game1.player.CurrentToolIndex = i;
                return true;
            }
        }
        return false;
    }

    /// <summary>Keep the green bar centred on the fish.</summary>
    private void PlayMinigame(BobberBar bar)
    {
        float fish = _reflection.GetField<float>(bar, "bobberPosition").GetValue();
        int height = _reflection.GetField<int>(bar, "bobberBarHeight").GetValue();
        float target = Math.Clamp(fish + 16 - height / 2f, 0, TrackHeight - height);
        _reflection.GetField<float>(bar, "bobberBarPos").SetValue(target);
        _reflection.GetField<float>(bar, "bobberBarSpeed").SetValue(0f);
    }
}
