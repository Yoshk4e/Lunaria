using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record MultiRewardUsage(uint ActivityId, long Period, uint Count);

public sealed record MultiRewardSave
{
    public IReadOnlyList<MultiRewardUsage> Usage { get; init; } = [];
}

public sealed partial class MultiRewardManager(MultiRewardAssets assets) : TrackedObject
{
    private MultiRewardSave __tracked_state = new();
    [Tracked] private partial MultiRewardSave _state { get; set; }
    public MultiRewardSave Save => _state;

    private static long Period(PMultiRewardActivityTable row, DateTimeOffset now)
    {
        var day = GameDay.Start(now);

        return row.CountType switch {
            MultiRewardReset.Daily => day.ToUnixTimeSeconds(),
            MultiRewardReset.Weekly => day.AddDays(-((int)day.DayOfWeek + 6) % 7).ToUnixTimeSeconds(),
            MultiRewardReset.Activity => 0,
            _ => throw new InvalidDataException("Unknown multi-reward reset")
        };
    }

    public IReadOnlyList<SCMultiRewardActivityCountNtf> Refresh(DateTimeOffset now)
    {
        var notifications = new List<SCMultiRewardActivityCountNtf>();

        var next = _state.Usage.Select(usage => {
            var row = assets.Activity(usage.ActivityId)!;
            var period = Period(row, now);
            if (period <= usage.Period) return usage;

            notifications.Add(new() { ActivityId = row.Id, RemainCount = row.Count });
            return usage with { Period = period, Count = 0 };
        }).ToArray();
        if (notifications.Count > 0) _state = _state with { Usage = next };
        return notifications;
    }

    public uint Remaining(uint id) => assets.Activity(id)!.Count - (_state.Usage.FirstOrDefault(row => row.ActivityId == id)?.Count ?? 0);

    public uint Consume(uint id, uint requested, DateTimeOffset now)
    {
        var count = Math.Min(Remaining(id), requested);
        if (count == 0) return 0;

        var previous = _state.Usage.FirstOrDefault(row => row.ActivityId == id) ?? new(id, Period(assets.Activity(id)!, now), 0);
        var next = previous with { Count = checked(previous.Count + count) };
        _state = _state with { Usage = _state.Usage.Where(row => row.ActivityId != id).Append(next).OrderBy(row => row.ActivityId).ToArray() };
        return count;
    }

    public void Load(MultiRewardSave state)
    {
        if (state.Usage.Select(row => row.ActivityId).Distinct().Count() != state.Usage.Count
            || state.Usage.Any(row => assets.Activity(row.ActivityId) is not {} config || row.Count > config.Count || row.Period < 0))
            throw new InvalidDataException("Invalid saved multi-reward usage");

        _state = state;
        AcceptLoadedState();
    }
}
