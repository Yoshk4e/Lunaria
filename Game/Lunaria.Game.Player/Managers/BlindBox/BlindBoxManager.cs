using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BlindBoxDraw(uint DropId, ulong Time);
public sealed record BlindBoxProgress(uint ActivityId, IReadOnlyList<BlindBoxDraw> Draws);

public sealed record BlindBoxSave
{
    public IReadOnlyList<BlindBoxProgress> Activities { get; init; } = [];
}

public sealed partial class BlindBoxManager(BlindBoxAssets assets) : TrackedObject
{
    private BlindBoxSave __tracked_state = new();
    [Tracked] private partial BlindBoxSave _state { get; set; }
    public BlindBoxSave Save => _state;

    public IReadOnlyList<BlindBoxDraw> Draws(uint activity) =>
        _state.Activities.FirstOrDefault(row => row.ActivityId == activity)?.Draws ?? [];

    public bool IsComplete(uint activity) => assets.Activity(activity) is { } config && Draws(activity).Count >= config.PullCount;

    public BlindboxActivityInfo Query(uint activity) => new() { ActivityId = activity, DrawRecords = { Draws(activity).Select(ToProto) } };

    public BlindboxDrawRecord Add(uint activity, uint drop, DateTimeOffset now)
    {
        var draw = new BlindBoxDraw(drop, checked((ulong)now.ToUnixTimeSeconds()));
        var progress = new BlindBoxProgress(activity, Draws(activity).Append(draw).ToArray());

        _state = _state with {
            Activities = _state.Activities.Where(row => row.ActivityId != activity).Append(progress).OrderBy(row => row.ActivityId).ToArray()
        };
        return ToProto(draw);
    }

    public void Load(BlindBoxSave state)
    {
        if (state.Activities.Select(row => row.ActivityId).Distinct().Count() != state.Activities.Count)
            throw new InvalidDataException("Duplicate saved blind-box activity");

        foreach (var row in state.Activities)
        {
            if (assets.Activity(row.ActivityId) is not {} activity || row.Draws.Count > activity.PullCount
                                                                   || row.Draws.Select(draw => draw.DropId).Distinct().Count() !=
                                                                   row.Draws.Count
                                                                   || row.Draws.Any(draw =>
                                                                       draw.Time == 0 || !assets.Pool(row.ActivityId)
                                                                           .Any(prize => prize.Id == draw.DropId)))
                throw new InvalidDataException($"Invalid saved blind-box activity {row.ActivityId}");
        }
        _state = state;
        AcceptLoadedState();
    }

    private static BlindboxDrawRecord ToProto(BlindBoxDraw row) => new() { DropId = row.DropId, DrawTime = row.Time };
}
