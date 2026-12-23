using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record AbyssRoomClear(uint Index, uint Id, ulong Milliseconds);
public sealed record AbyssLayerState(uint Abyss, uint Layer, uint Stars, uint Clears, IReadOnlyList<AbyssRoomClear> Rooms);

public sealed record AbyssRun(uint Abyss, uint Layer, uint Room, ulong PlayId)
{
    public IReadOnlyList<AbyssRoomClear> Completed { get; init; } = [];
    public bool RoomWon { get; init; }
    public bool RoomFinished { get; init; }
}

public sealed record AbyssClaimState(uint Abyss, uint Stars);

public sealed record AbyssSave
{
    public AbyssRun? Active { get; init; }
    public IReadOnlyList<AbyssLayerState> Layers { get; init; } = [];
    public IReadOnlyList<AbyssClaimState> Claims { get; init; } = [];
}

public sealed partial class AbyssManager(AbyssAssets assets) : TrackedObject
{
    private AbyssSave __tracked_state = new();
    [Tracked] private partial AbyssSave _state { get; set; }
    public AbyssSave Save => _state;
    public AbyssRun? Active => _state.Active;

    public AbyssLayerState Layer(uint abyss, uint layer) => _state.Layers.FirstOrDefault(row => row.Abyss == abyss && row.Layer == layer)
                                                            ?? new(abyss, layer, 0, 0, []);

    public uint Stars(uint abyss) => checked((uint)_state.Layers.Where(row => abyss == 0 || row.Abyss == abyss).Sum(row => row.Stars));

    public uint Highest(uint abyss) => _state.Layers.Where(row => (abyss == 0 || row.Abyss == abyss) && row.Clears > 0)
        .Select(row => row.Layer).DefaultIfEmpty().Max();

    public uint Claimed(uint abyss) => _state.Claims.FirstOrDefault(row => row.Abyss == abyss)?.Stars ?? 0;

    public bool MatchesBattle(uint field) => Active is {} active && assets.Room(active.Abyss, active.Layer, active.Room)?.BattleId == field
                                                                 && active.Completed.Count <
                                                                 assets.Layer(active.Abyss, active.Layer)!.RoomId.Count;

    public int CheckEnter(uint abyss, uint layer, uint room)
    {
        if (assets.Get(abyss) is null) return (int)EnmTextCode.EnmTextAbyssNotExist;
        if (assets.Layer(abyss, layer) is null) return (int)EnmTextCode.EnmTextAbyssLayerNotExist;
        if (layer > 1 && Layer(abyss, layer - 1).Clears == 0) return (int)EnmTextCode.EnmTextAbyssLayerNotUnlocked;
        if (assets.Room(abyss, layer, room) is null) return (int)EnmTextCode.EnmTextAbyssRoomNotExist;

        return room != 1 && (Active is not {} active || active.Abyss != abyss || active.Layer != layer || active.Room != room) ?
            (int)EnmTextCode.EnmTextAbyssRoomNotUnlocked :
            0;
    }

    public void Enter(uint abyss, uint layer, uint room, ulong playId)
    {
        if (room != 1 && Active is {} active && active.Abyss == abyss && active.Layer == layer && active.Room == room) return;

        _state = _state with { Active = new(abyss, layer, room, playId) };
    }

    public void RecordBattle(uint field, bool victory)
    {
        if (MatchesBattle(field)) _state = _state with { Active = Active! with { RoomWon = victory, RoomFinished = true } };
    }

    public SCResAbyssProgressUpdate Progress(CSReqAbyssProgressUpdate request, ulong nextPlayId)
    {
        if (Active is not {} run || run.Abyss != request.AbyssId || run.Layer != request.Layer)
            return new() { Result = (int)EnmTextCode.EnmTextAbyssNotStart };

        var layer = assets.Layer(run.Abyss, run.Layer)!;

        if (request.Room != run.Room || !run.RoomFinished || run.Completed.Any(row => row.Index == request.Room))
            return new() { Result = (int)EnmTextCode.EnmTextAbyssLayerNotFinish };
        if (!run.RoomWon) return new();

        if (request.FinishTime == 0 || request.FinishTime > layer.DungeonTime
                                    || run.Completed.Aggregate(0UL, (sum, row) => sum + row.Milliseconds) + request.FinishTime >
                                    layer.DungeonTime)
            return new() { Result = (int)EnmTextCode.EnmTextAbyssLayerNotFinish };

        var completed = run.Completed.Append(new AbyssRoomClear(run.Room, assets.Room(run.Abyss, run.Layer, run.Room)!.Id, request.FinishTime))
            .ToArray();
        var last = run.Room == layer.RoomId.Count;

        _state = _state with {
            Active = run with {
                Completed = completed,
                Room = last ? run.Room : run.Room + 1,
                PlayId = last ? run.PlayId : nextPlayId,
                RoomWon = false,
                RoomFinished = false
            }
        };
        return new() { PlayId = Active!.PlayId };
    }

    public SCResAbyssFinish Finish(CSReqAbyssFinish request)
    {
        if (Active is not {} run || run.Abyss != request.AbyssId) return new() { Result = (int)EnmTextCode.EnmTextAbyssNotStart };

        var layer = assets.Layer(run.Abyss, run.Layer)!;

        if (!Enum.IsDefined(request.FinishReason) || request.IsWin && (request.FinishReason != EnmAbyssFinishReason.Normal
                                                                       || run.Completed.Count != layer.RoomId.Count))
            return new() { Result = (int)EnmTextCode.EnmTextAbyssLayerNotFinish };

        var old = Layer(run.Abyss, run.Layer);

        var earned = request.IsWin ?
            assets.Targets(run.Abyss, run.Layer, run.Completed.Aggregate(0UL, (sum, row) => sum + row.Milliseconds)) :
            [];

        if (request.TaskFinish.Distinct().Count() != request.TaskFinish.Count || request.TaskFinish.Any(id => !earned.Contains(id)))
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        var stars = checked((uint)earned.Count);

        if (request.IsWin)
        {
            var next = old with {
                Stars = Math.Max(old.Stars, stars),
                Clears = checked(old.Clears + 1),
                Rooms = old.Clears == 0 || stars > old.Stars || stars == old.Stars
                && run.Completed.Sum(row => (decimal)row.Milliseconds) < old.Rooms.Sum(row => (decimal)row.Milliseconds) ?
                    run.Completed :
                    old.Rooms
            };

            _state = _state with {
                Layers = _state.Layers.Where(row => row.Abyss != run.Abyss || row.Layer != run.Layer)
                    .Append(next).OrderBy(row => row.Abyss).ThenBy(row => row.Layer).ToArray()
            };
        }
        _state = _state with { Active = null };

        return new() {
            AbyssId = run.Abyss, Layer = run.Layer, CurStar = stars, LayerStar = Layer(run.Abyss, run.Layer).Stars,
            AbyssStar = Stars(run.Abyss)
        };
    }

    public IReadOnlyList<uint> Claimable(uint abyss) => assets.Rewards.Where(row => row.AbyssId == abyss
                                                                                    && row.Star <= Stars(abyss) && row.Star > Claimed(abyss))
        .Select(row => row.Id).ToArray();

    public void Claim(uint abyss, IReadOnlyList<uint> rewards)
    {
        var stars = assets.Rewards.Where(row => rewards.Contains(row.Id)).Max(row => row.Star);

        _state = _state with {
            Claims = _state.Claims.Where(row => row.Abyss != abyss).Append(new(abyss, stars)).OrderBy(row => row.Abyss).ToArray()
        };
    }
}
