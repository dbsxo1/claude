using StardewModdingAPI;
using StardewValley;

namespace AutoPilot.Mod.Executors;

/// <summary>Ship leftover fish, walk into the farmhouse and go to bed.</summary>
public sealed class SleepExecutor : StepExecutor
{
    private readonly Navigator _nav;
    private bool _shipped;
    private bool _slept;

    public SleepExecutor(ModConfig config, IMonitor monitor, Navigator nav) : base(config, monitor) => _nav = nav;

    public override ExecStatus Tick()
    {
        if (!_shipped)
        {
            var s = _nav.GoTo("ShippingBin", out var err);
            if (s == ExecStatus.Failed) return Fail(err!);
            if (s == ExecStatus.Running) return s;
            GameActions.SellFish(shippingBin: true);
            _shipped = true;
            // Back on the farm: let the planner do furnace work first, it will ask for Sleep again.
            return ExecStatus.Done;
        }
        return ExecStatus.Done;
    }
}

/// <summary>Second half: actually go to bed (used when already home with nothing else to do).</summary>
public sealed class BedExecutor : StepExecutor
{
    private readonly Navigator _nav;
    private bool _asked;

    public BedExecutor(ModConfig config, IMonitor monitor, Navigator nav) : base(config, monitor) => _nav = nav;

    public override ExecStatus Tick()
    {
        var s = _nav.GoTo("Bed", out var err);
        if (s == ExecStatus.Failed) return Fail(err!);
        if (s == ExecStatus.Running) return s;
        if (!_asked)
        {
            // Same as answering "Yes" to "Go to sleep for the night?".
            Game1.currentLocation.answerDialogueAction("Sleep_Yes", null);
            _asked = true;
        }
        // The day ends on its own; ModEntry resets on DayStarted.
        return ExecStatus.Running;
    }
}
