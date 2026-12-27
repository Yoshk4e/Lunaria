using Lunaria.Common.Tracking;
using Google.Protobuf;
using Lunaria.Game.Resources;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player : TrackedObject
{
    private WeatherType __trackedCurrentWeather = default!;
    [Tracked]
    public partial WeatherType CurrentWeather { get; private set; }

    [Untracked]
    private readonly HashSet<EnmGameTimeLockReason> _gameTimeLocks = [];

    public void LoadWeather(uint? weather)
    {
        using var operationTime = BeginOperation();
        CurrentWeather = (WeatherType)(weather is { } id && WorldTimeRules.WeatherExists(id) ? id : assets.Starter.Weather);
    }

    /// <summary>Weather zero selects the client UI's random option for the destination period.</summary>
    public SCGameTimeSetupRes SetupGameTime(CSGameTimeSetupReq request)
    {
        using var operationTime = BeginOperation();
        var reply = new SCGameTimeSetupRes { Result = 0, SlipToTime = GameTimeMinutes, Weather = (uint)CurrentWeather };
        if (request.ReasonCase != CSGameTimeSetupReq.ReasonOneofCase.None)
        {
            var reason = request.HasLock ? request.Lock : request.Unlock;
            if (reason == EnmGameTimeLockReason.TrackedInvalid || !Enum.IsDefined(reason))
                reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            else if (request.HasLock)
            {
                _gameTimeLocks.Add(reason);
                reply.Lock = reason;
            } else
            {
                _gameTimeLocks.Remove(reason);
                reply.Unlock = reason;
            }
            return reply;
        }
        var weather = request.Weather;
        if (_gameTimeLocks.Count != 0 || request.SlipToTime >= 2 * WorldTimeRules.MinutesPerDay)
        {
            reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
            return reply;
        }
        if (weather != 0 && !WorldTimeRules.WeatherExists(weather))
            return new SCGameTimeSetupRes { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        // The client adds a day to any time that falls on the next one, so 6:00 tomorrow arrives as 30:00.
        var target = request.SlipToTime % WorldTimeRules.MinutesPerDay;
        var elapsedMinutes = (target + WorldTimeRules.MinutesPerDay - GameTimeMinutes) % WorldTimeRules.MinutesPerDay;
        var selected = weather == 0
            ? assets.GameTime.ChooseWeather(target, RandomSources.Weather)
            : (WeatherType)weather;
        if (selected != CurrentWeather)
        {
            CurrentWeather = selected;

        }
        // Capture the reply before a completed target changes time again. Later changes use slip notifications.
        reply.SlipToTime = target;
        reply.Weather = (uint)CurrentWeather;
        AdvanceGameTime(elapsedMinutes);
        return reply;
    }

    private void ApplyTaskEnvironment(TaskProgressResult result, List<IMessage> notifications)
    {
        if (!result.Recorded || result.TaskFailed) return;
        foreach (var step in result.PassedSteps)
        {
            var change = assets.Tasks.EnvironmentAfterStep(result.TaskType, step);
            var previous = GameTimeMinutes;
            var next = change.MinuteOfDay ?? (previous + change.AdvanceMinutes % WorldTimeRules.MinutesPerDay) % WorldTimeRules.MinutesPerDay;
            var weather = change.Weather ?? CurrentWeather;
            var elapsed = change.MinuteOfDay is null ? change.AdvanceMinutes : (next + WorldTimeRules.MinutesPerDay - previous) % WorldTimeRules.MinutesPerDay;
            if (elapsed == 0 && weather == CurrentWeather) continue;
            GameTimeMinutes = next;
            CurrentWeather = weather;

            notifications.Add(new SCGameTimeSlipNtf {
                SlipToTime = next, CurWeather = (uint)weather
            });
            foreach (var target in Tasks.OnGameTimeAdvanced(previous, elapsed))
                _pendingTimeTargets.Enqueue(target);
        }
    }
}
