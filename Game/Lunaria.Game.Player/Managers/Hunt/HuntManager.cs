using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record HuntNodeState(uint Id, EnmHuntNodeStatus Status);

public sealed record HuntEntryState(uint Id, EnmHuntStatus Status, uint Stage, IReadOnlyList<HuntNodeState> Nodes)
{
    public uint Completions { get; init; }
}

public sealed record HuntColumnState(uint Index, uint Hunt, long RefreshAt);

public sealed record HuntBoardState(uint Id, long Day, uint SpeedUps, IReadOnlyList<HuntColumnState> Columns)
{
    public uint Refreshes { get; init; }
}

public sealed record HuntSave
{
    public uint Current { get; init; }
    public IReadOnlyList<HuntEntryState> Entries { get; init; } = [];
    public IReadOnlyList<HuntBoardState> Boards { get; init; } = [];
}

public sealed partial class HuntManager(HuntAssets assets) : TrackedObject
{
    private HuntSave __tracked_state = new();
    [Tracked] private partial HuntSave _state { get; set; }
    public HuntSave Save => _state;
    public HuntEntryState? Entry(uint id) => _state.Entries.FirstOrDefault(row => row.Id == id);

    private void Store(HuntEntryState entry) => _state = _state with {
        Entries = _state.Entries.Where(row => row.Id != entry.Id).Append(entry).OrderBy(row => row.Id).ToArray()
    };

    private void Store(HuntBoardState board) => _state = _state with {
        Boards = _state.Boards.Where(row => row.Id != board.Id).Append(board).OrderBy(row => row.Id).ToArray()
    };

    public HuntBook Book() => new() { CurHuntId = _state.Current, HuntEntries = { _state.Entries.Select(ToProto) } };

    public static HuntEntry ToProto(HuntEntryState entry) => new() {
        HuntId = entry.Id, Status = entry.Status, StageId = entry.Stage,
        Nodes = { entry.Nodes.Select(row => new HuntNode { NodeId = row.Id, Status = row.Status }) }
    };

    public ulong Completed(uint hunt) =>
        hunt == 0 ? _state.Entries.Aggregate(0UL, (sum, row) => sum + row.Completions) : Entry(hunt)?.Completions ?? 0;

    public int CheckAccept(uint id, EnmHuntAcceptType type, uint board)
    {
        if (assets.Hunt(id) is null) return (int)EnmTextCode.EnmTextHuntConfigNotFound;

        var entry = Entry(id);

        if (entry?.Status == EnmHuntStatus.Accepted || entry is null && _state.Entries.Count >= assets.EntryCapacity)
            return (int)EnmTextCode.EnmTextHuntEntryStatusInvalid;

        if (type == EnmHuntAcceptType.Board)
            return _state.Boards.Any(row => row.Id == board && row.Columns.Any(column => column.Hunt == id && column.RefreshAt == 0)) ?
                0 :
                (int)EnmTextCode.EnmTextHuntBoardColumnStatusInvalid;
        if (entry?.Status == EnmHuntStatus.Completed) return (int)EnmTextCode.EnmTextHuntAlreadyCompleted;

        // Dialog requests resume a known entry. Item and system issuance must originate on the server.
        return type == EnmHuntAcceptType.Dialog && board == 0 && entry?.Status == EnmHuntStatus.Pending ?
            0 :
            (int)EnmTextCode.EnmTextHuntEntryStatusInvalid;
    }

    public void Accept(uint id, uint board, DateTimeOffset now)
    {
        var entry = Entry(id);

        if (entry is null || entry.Status == EnmHuntStatus.Completed)
        {
            var first = assets.Hunt(id)!.StageIdList.First();

            entry = new(id, EnmHuntStatus.Accepted, first,
                    assets.Stage(first)!.NodeIdList.Select(node => new HuntNodeState(node, EnmHuntNodeStatus.Active)).ToArray())
                { Completions = entry?.Completions ?? 0 };
        }
        Store(entry with { Status = EnmHuntStatus.Accepted });
        _state = _state with { Current = id };
        if (board == 0) return;

        var state = _state.Boards.Single(row => row.Id == board);
        var definition = assets.Board(board)!;

        Store(state with {
            Columns = state.Columns.Select(column =>
                column.Hunt != id ?
                    column :
                    column with {
                        Hunt = 0,
                        RefreshAt = checked(now.ToUnixTimeSeconds() +
                                            (long)TimeSpan.FromMinutes(definition.AcceptRefreshTime[(int)column.Index - 1]).TotalSeconds)
                    }).ToArray()
        });
    }

    public int Activate(uint id)
    {
        if (Entry(id)?.Status != EnmHuntStatus.Accepted) return (int)EnmTextCode.EnmTextHuntEntryStatusInvalid;

        _state = _state with { Current = id };
        return 0;
    }

    public int GiveUp(uint id)
    {
        if (Entry(id) is not { Status: EnmHuntStatus.Accepted } entry) return (int)EnmTextCode.EnmTextHuntEntryStatusInvalid;

        Store(entry with { Status = EnmHuntStatus.Pending });
        if (_state.Current == id) _state = _state with { Current = 0 };
        return 0;
    }

    public bool StageComplete(HuntEntryState entry) => entry.Nodes.Where(node => node.Status == EnmHuntNodeStatus.Completed
                                                                                 && assets.Stage(entry.Stage)!.NodeIdList.Contains(node.Id))
        .Sum(node => assets.Node(node.Id).Percent) >= assets.Stage(entry.Stage)!.Percent;

    public int CheckUnlock(uint id, uint stage)
    {
        if (Entry(id) is not { Status: EnmHuntStatus.Accepted } entry) return (int)EnmTextCode.EnmTextHuntEntryStatusInvalid;

        var stages = assets.Hunt(id)!.StageIdList;
        var current = stages.IndexOf(entry.Stage);
        if (current + 1 >= stages.Count || stages[current + 1] != stage) return (int)EnmTextCode.EnmTextHuntStageNotFound;

        return StageComplete(entry) ? 0 : (int)EnmTextCode.EnmTextHuntStageProgressNotEnough;
    }

    public void Unlock(uint id, uint stage)
    {
        var entry = Entry(id)!;
        var abandon = assets.Stage(entry.Stage)!.GiveUpNodeTask != 0;

        var previous = entry.Nodes.Select(node =>
            abandon && node.Status == EnmHuntNodeStatus.Active ? node with { Status = EnmHuntNodeStatus.Abandoned } : node);

        Store(entry with {
            Stage = stage,
            Nodes = previous.Concat(assets.Stage(stage)!.NodeIdList.Select(node => new HuntNodeState(node, EnmHuntNodeStatus.Active)))
                .ToArray()
        });
    }

    public IReadOnlyList<uint> Reconcile(Func<uint, uint, bool> finished)
    {
        var completed = new List<uint>();

        foreach (var original in _state.Entries.Where(row => row.Status == EnmHuntStatus.Accepted).ToArray())
        {
            var entry = original with {
                Nodes = original.Nodes.Select(node => node.Status == EnmHuntNodeStatus.Active
                                                      && finished(assets.Node(node.Id).TaskType, assets.Node(node.Id).TaskId) ?
                    node with { Status = EnmHuntNodeStatus.Completed } :
                    node).ToArray()
            };
            Store(entry);
            if (!StageComplete(entry)) continue;

            var stages = assets.Hunt(entry.Id)!.StageIdList;
            var index = stages.IndexOf(entry.Stage);

            if (index + 1 < stages.Count)
            {
                if (assets.Stage(stages[index + 1])!.AutoUnlock != 0) Unlock(entry.Id, stages[index + 1]);
                continue;
            }
            Store(entry with { Status = EnmHuntStatus.Completed, Completions = checked(entry.Completions + 1) });
            if (_state.Current == entry.Id) _state = _state with { Current = 0 };
            completed.Add(entry.Id);
        }
        return completed;
    }
}
