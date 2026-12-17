using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public readonly record struct TaskStepEnvironment(uint? MinuteOfDay, WeatherType? Weather, uint AdvanceMinutes = 0);
public enum TaskTimeMode { AdvanceHours = 1, SetTime = 2 }

public static class WorldTimeRules
{
    public const uint MinutesPerHour = 60;
    public const uint MinutesPerDay = 24 * MinutesPerHour;
    public static bool WeatherExists(uint id) => Enum.IsDefined((WeatherType)id);

    public static TaskStepEnvironment ParseStep(PTaskStepsTyped step)
    {
        if (step.SetGameWeather != 0 && !WeatherExists(step.SetGameWeather))
            throw new ResourceException("P_TaskSteps", $"step {step.Id} names unknown weather {step.SetGameWeather}");

        uint? minute = null;
        uint advance = 0;
        if (step.PushGameTime.Count != 0)
        {
            if (step.PushGameTime.Count != 2 || !int.TryParse(step.PushGameTime[0], out var mode)
                || !Enum.IsDefined((TaskTimeMode)mode))
                throw new ResourceException("P_TaskSteps", $"step {step.Id} has unsupported push_game_time [{string.Join(",", step.PushGameTime)}]");
            var value = ParseMinutes(step.PushGameTime[1], step.Id);
            if ((TaskTimeMode)mode == TaskTimeMode.AdvanceHours) advance = value;
            else if (value <= MinutesPerDay) minute = value % MinutesPerDay;
            else throw new ResourceException("P_TaskSteps", $"step {step.Id} specifies an invalid time of day");
        }
        return new TaskStepEnvironment(minute, step.SetGameWeather == 0 ? null : (WeatherType)step.SetGameWeather, advance);
    }

    private static uint ParseMinutes(string text, ulong step)
    {
        var parts = text.Split(':');
        if (parts.Length == 2 && uint.TryParse(parts[0], out var hours) && uint.TryParse(parts[1], out var minutes)
            && hours <= 24 && minutes < MinutesPerHour && (hours < 24 || minutes == 0))
            return hours * MinutesPerHour + minutes;
        if (parts.Length == 1 && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var hour)
            && hour >= 0 && hour * MinutesPerHour <= uint.MaxValue && decimal.Truncate(hour * MinutesPerHour) == hour * MinutesPerHour)
            return (uint)(hour * MinutesPerHour);
        throw new ResourceException("P_TaskSteps", $"step {step} has invalid time {text}");
    }
}
