using System.Globalization;
using System.Text;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace AutoPilot.Mod;

/// <summary>
/// Writes what actually happens in play (manual or autopilot) to CSV files in the mod's "records" folder,
/// so the simulation can use measured numbers instead of guesses:
///  - casts.csv : one row per cast — bite wait, minigame length, whole cycle, what was caught and its price
///  - trips.csv : every location change with game time (to measure travel time between places)
///  - days.csv  : per day — money, minutes spent fishing, catches and their total sell value, bait used
/// </summary>
public sealed class Recorder
{
    private readonly IMonitor _monitor;
    private readonly string _dir;
    private readonly Func<bool> _autopilotOn;

    // cast tracking (real seconds from the game clock, which pauses with the game)
    private enum CastState { Idle, Waiting, Nibbling, Minigame }
    private CastState _state = CastState.Idle;
    private double _castAt, _biteAt, _minigameAt, _lastCatchEnd = -1;
    private int _castGameTime;
    private bool _baitedCast;

    // per-day counters
    private int _dayStartMoney, _fishingMinutes, _catches, _catchValue, _baitUsed;

    public Recorder(IModHelper helper, IMonitor monitor, Func<bool> autopilotOn)
    {
        _monitor = monitor;
        _autopilotOn = autopilotOn;
        _dir = Path.Combine(helper.DirectoryPath, "records");
        Directory.CreateDirectory(_dir);

        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.GameLoop.TimeChanged += OnTimeChanged;
        helper.Events.GameLoop.DayStarted += (_, _) => StartDay();
        helper.Events.GameLoop.DayEnding += (_, _) => EndDay();
        helper.Events.GameLoop.SaveLoaded += (_, _) => StartDay();
        helper.Events.Player.Warped += OnWarped;
        helper.Events.Player.InventoryChanged += OnInventoryChanged;
    }

    private static double Now => Game1.currentGameTime?.TotalGameTime.TotalSeconds ?? 0;
    private static string Date => $"Y{Game1.year} {Game1.currentSeason} {Game1.dayOfMonth}";
    private static string Weather => Game1.isRaining ? (Game1.isLightning ? "storm" : "rain") : "sun";

    // ------------------------------------------------------------------ casts

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady) return;
        var rod = Game1.player.CurrentTool as FishingRod;
        bool minigame = Game1.activeClickableMenu is BobberBar;

        switch (_state)
        {
            case CastState.Idle:
                if (rod is { isFishing: true } && !rod.isNibbling)
                {
                    _state = CastState.Waiting;
                    _castAt = Now;
                    _castGameTime = Game1.timeOfDay;
                    _baitedCast = rod.attachments.Count > 0 && rod.attachments[0] != null;
                }
                break;

            case CastState.Waiting:
                if (rod is { isNibbling: true }) { _state = CastState.Nibbling; _biteAt = Now; }
                else if (rod is not { isFishing: true }) { WriteCast("reeled_in_early", null); _state = CastState.Idle; }
                break;

            case CastState.Nibbling:
                if (minigame) { _state = CastState.Minigame; _minigameAt = Now; }
                else if (rod is not { isFishing: true } && rod is not { isReeling: true } && rod is not { fishCaught: true })
                {
                    // Trash and other non-fish items skip the minigame: the inventory event records them.
                    if (rod is not { pullingOutOfWater: true }) { WriteCast("missed_bite", null); _state = CastState.Idle; }
                }
                break;

            case CastState.Minigame:
                if (!minigame && rod is not { fishCaught: true } && rod is not { pullingOutOfWater: true })
                {
                    WriteCast("escaped", null);
                    _state = CastState.Idle;
                }
                break;
        }
    }

    private void OnInventoryChanged(object? sender, InventoryChangedEventArgs e)
    {
        if (!e.IsLocalPlayer || Game1.player.CurrentTool is not FishingRod || _state == CastState.Idle) return;

        var gained = e.Added.Select(i => (item: i, count: i.Stack))
            .Concat(e.QuantityChanged.Where(c => c.NewSize > c.OldSize).Select(c => (item: c.Item, count: c.NewSize - c.OldSize)))
            .ToList();
        if (gained.Count > 0 && _baitedCast) _baitUsed++; // one bait per catch
        foreach (var (item, count) in gained)
        {
            WriteCast("caught", (item, count));
            if (item is SObject o && o.Category == SObject.FishCategory)
            {
                _catches += count;
                _catchValue += o.sellToStorePrice() * count;
            }
        }
        _lastCatchEnd = Now;
        _state = CastState.Idle;
    }

    private void WriteCast(string result, (Item item, int count)? caught)
    {
        double end = Now;
        double wait = (_state >= CastState.Nibbling ? _biteAt : end) - _castAt;
        double game = _state == CastState.Minigame || (_state >= CastState.Nibbling && _minigameAt > _biteAt) ? end - _minigameAt : 0;
        double cycle = _lastCatchEnd >= 0 && _castAt - _lastCatchEnd < 120 ? end - _lastCatchEnd : end - _castAt;
        var item = caught?.item;
        Append("casts.csv",
            "date,cast_time,location,weather,fishing_level,rod_level,baited,bite_wait_s,minigame_s,cycle_s,result,item_id,item_name,quality,count,unit_price,autopilot",
            Date, _castGameTime, Game1.currentLocation?.NameOrUniqueName, Weather, Game1.player.FishingLevel,
            (Game1.player.CurrentTool as FishingRod)?.UpgradeLevel, _baitedCast,
            F(wait), F(game), F(cycle), result, item?.QualifiedItemId, item?.DisplayName, (item as SObject)?.Quality,
            caught?.count, (item as SObject)?.sellToStorePrice(), _autopilotOn());
    }

    // ------------------------------------------------------------------ trips & days

    private void OnWarped(object? sender, WarpedEventArgs e)
    {
        if (!e.IsLocalPlayer) return;
        Append("trips.csv", "date,time,from,to,autopilot",
            Date, Game1.timeOfDay, e.OldLocation?.NameOrUniqueName, e.NewLocation?.NameOrUniqueName, _autopilotOn());
    }

    private void OnTimeChanged(object? sender, TimeChangedEventArgs e)
    {
        if (_state != CastState.Idle || Game1.activeClickableMenu is BobberBar) _fishingMinutes += 10;
    }

    private void StartDay()
    {
        _dayStartMoney = Game1.player.Money;
        _fishingMinutes = _catches = _catchValue = _baitUsed = 0;
        _state = CastState.Idle;
        _lastCatchEnd = -1;
    }

    private void EndDay()
    {
        Append("days.csv", "date,weather,money_start,money_end,fishing_minutes,catches,catch_value,bait_used,fishing_level,rod_level",
            Date, Weather, _dayStartMoney, Game1.player.Money, _fishingMinutes, _catches, _catchValue,
            _baitUsed, Game1.player.FishingLevel, SnapshotReader.BestRod()?.UpgradeLevel);
    }

    // ------------------------------------------------------------------ csv

    private static string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    private void Append(string file, string header, params object?[] values)
    {
        try
        {
            string path = Path.Combine(_dir, file);
            var sb = new StringBuilder();
            if (!File.Exists(path)) sb.AppendLine(header);
            sb.AppendLine(string.Join(",", values.Select(Csv)));
            File.AppendAllText(path, sb.ToString());
        }
        catch (Exception ex)
        {
            _monitor.Log($"기록 저장 실패 ({file}): {ex.Message}", LogLevel.Warn);
        }
    }

    private static string Csv(object? v)
    {
        string s = v switch
        {
            null => "",
            bool b => b ? "1" : "0",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => v.ToString() ?? "",
        };
        return s.Contains(',') || s.Contains('"') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
    }
}
