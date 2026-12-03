using StardewModdingAPI;
using StardewValley;

namespace AutoPilot.Mod.Executors;

public enum ExecStatus { Running, Done, Failed }

/// <summary>Carries out one planner step over several game ticks.</summary>
public abstract class StepExecutor
{
    protected readonly ModConfig Config;
    protected readonly IMonitor Monitor;
    public string? Error { get; protected set; }

    protected StepExecutor(ModConfig config, IMonitor monitor) { Config = config; Monitor = monitor; }

    public abstract ExecStatus Tick();

    /// <summary>Called when the player turns autopilot off mid-step.</summary>
    public virtual void Cancel() { }

    protected ExecStatus Fail(string message) { Error = message; return ExecStatus.Failed; }
}

/// <summary>
/// Gets the farmer to a named <see cref="Spot"/>. Teleport mode only for now.
/// </summary>
public sealed class Navigator
{
    private readonly ModConfig _config;
    private string? _requested;

    public Navigator(ModConfig config) => _config = config;

    /// <returns>Done when standing on the spot, Running while warping, Failed with a reason otherwise.</returns>
    public ExecStatus GoTo(string spotName, out string? error)
    {
        error = null;
        if (!_config.Spots.TryGetValue(spotName, out var spot))
        { error = $"'{spotName}' 위치가 설정에 없습니다."; return ExecStatus.Failed; }
        if (!spot.IsSet)
        { error = $"'{spotName}' 좌표가 아직 없습니다. 그 자리에 서서 SMAPI 콘솔에 'autopilot_mark {spotName}' 을 입력하세요."; return ExecStatus.Failed; }

        bool there = Game1.currentLocation?.NameOrUniqueName == spot.Location
                     && Game1.player.TilePoint.X == spot.X && Game1.player.TilePoint.Y == spot.Y;
        if (there && Context.IsPlayerFree)
        {
            Game1.player.FacingDirection = spot.Facing;
            _requested = null;
            return ExecStatus.Done;
        }

        if (_requested != spotName && Context.IsPlayerFree)
        {
            if (!_config.TravelMode.Equals("Teleport", StringComparison.OrdinalIgnoreCase))
            { error = $"이동 방식 '{_config.TravelMode}' 은 아직 지원하지 않습니다. config.json에서 Teleport로 두세요."; return ExecStatus.Failed; }

            Game1.warpFarmer(spot.Location, spot.X, spot.Y, spot.Facing);
            _requested = spotName;
        }
        return ExecStatus.Running;
    }
}

/// <summary>Go somewhere, then run an instant action there.</summary>
public sealed class TravelThenAct : StepExecutor
{
    private readonly Navigator _nav;
    private readonly string _spot;
    private readonly Func<string?> _action; // returns an error message, or null on success

    public TravelThenAct(ModConfig config, IMonitor monitor, Navigator nav, string spot, Func<string?> action)
        : base(config, monitor) { _nav = nav; _spot = spot; _action = action; }

    public override ExecStatus Tick()
    {
        var status = _nav.GoTo(_spot, out var err);
        if (status == ExecStatus.Failed) return Fail(err!);
        if (status == ExecStatus.Running) return status;

        var error = _action();
        return error == null ? ExecStatus.Done : Fail(error);
    }
}
