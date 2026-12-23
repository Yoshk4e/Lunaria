using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class HuntManager
{
    public HuntBoardState RefreshBoard(uint id, DateTimeOffset now, Random random)
    {
        var config = assets.Board(id) ?? throw new ArgumentException("Unknown hunt board", nameof(id));
        var day = GameDay.Start(now).ToUnixTimeSeconds();

        var board = _state.Boards.FirstOrDefault(row => row.Id == id) ?? new(id, day, 0,
            config.FirstRefreshHuntId.Select((hunt, index) => new HuntColumnState((uint)index + 1, hunt, 0)).ToArray());
        var next = board.Columns.ToArray();
        var refreshes = board.Refreshes;
        var timestamp = now.ToUnixTimeSeconds();

        foreach (var column in board.Columns.Where(column => (column.Hunt == 0 || column.RefreshAt != 0) && column.RefreshAt <= timestamp))
        {
            var excluded = _state.Entries.Where(row => row.Status != EnmHuntStatus.Completed).Select(row => row.Id)
                .Concat(next.Where(row => row.Index != column.Index).Select(row => row.Hunt)).ToHashSet();

            var hunt = refreshes == 0 && config.HuntIds.Contains(assets.FirstReplacement) && !excluded.Contains(assets.FirstReplacement) ?
                assets.FirstReplacement :
                assets.Select(config, excluded, random);
            next[(int)column.Index - 1] = column with { Hunt = hunt, RefreshAt = 0 };
            if (hunt != 0) refreshes = checked(refreshes + 1);
        }

        board = board with {
            Columns = next, Refreshes = refreshes, Day = Math.Max(day, board.Day), SpeedUps = day > board.Day ? 0 : board.SpeedUps
        };
        Store(board);
        return board;
    }

    public static HuntBoard ToProto(HuntBoardState board) => new()
        { BoardId = board.Id, SpeedUpCount = board.SpeedUps, Columns = { board.Columns.Select(ToProto) } };

    public static HuntBoardColumn ToProto(HuntColumnState column) => new() {
        ColumnIndex = column.Index, HuntId = column.Hunt, RefreshTime = checked((ulong)column.RefreshAt),
        Status = column.RefreshAt > 0 ? EnmHuntBoardColumnStatus.EnmHuntBoardColumnWaitRefresh
            : column.Hunt == 0 ? EnmHuntBoardColumnStatus.EnmHuntBoardColumnEmpty : EnmHuntBoardColumnStatus.EnmHuntBoardColumnAvailable
    };

    public int CheckSpeedUp(uint boardId, uint column)
    {
        var board = _state.Boards.FirstOrDefault(row => row.Id == boardId);
        if (board is null) return (int)EnmTextCode.EnmTextHuntBoardNotFound;
        if (board.Columns.FirstOrDefault(row => row.Index == column) is not {} slot) return (int)EnmTextCode.EnmTextHuntBoardColumnNotFound;
        if (slot.RefreshAt == 0) return (int)EnmTextCode.EnmTextHuntBoardColumnStatusInvalid;

        return assets.SpeedCost(board.SpeedUps + 1) is null ? (int)EnmTextCode.EnmTextHuntBoardSpeedUpCountInvalid : 0;
    }

    public uint SpeedUps(uint board) => _state.Boards.Single(row => row.Id == board).SpeedUps;

    public void SpeedUp(uint id, uint column, DateTimeOffset now)
    {
        var board = _state.Boards.Single(row => row.Id == id);
        var cost = assets.SpeedCost(board.SpeedUps + 1)!;

        Store(board with {
            SpeedUps = board.SpeedUps + 1,
            Columns = board.Columns.Select(row =>
                    row.Index != column ? row : row with { RefreshAt = Math.Max(now.ToUnixTimeSeconds(), row.RefreshAt - cost.ReduceTime) })
                .ToArray()
        });
    }

    public void Load(HuntSave state)
    {
        if (state.Entries.Count > assets.EntryCapacity || state.Entries.Select(row => row.Id).Distinct().Count() != state.Entries.Count
                                                       || state.Entries.Any(row => assets.Hunt(row.Id) is not {} hunt ||
                                                                                   !hunt.StageIdList.Contains(row.Stage)
                                                                                   || row.Status is not (EnmHuntStatus.Pending
                                                                                       or EnmHuntStatus.Accepted or EnmHuntStatus.Completed)
                                                                                   || row.Nodes.Count > (int)EnmSizeLimit.MaxHuntNodeLen ||
                                                                                   row.Nodes.Select(node => node.Id).Distinct().Count() !=
                                                                                   row.Nodes.Count
                                                                                   || row.Nodes.Any(node =>
                                                                                       !assets.Nodes(row.Id)
                                                                                           .Any(config => config.Id == node.Id) ||
                                                                                       node.Status == EnmHuntNodeStatus.Invalid ||
                                                                                       !Enum.IsDefined(node.Status)))
                                                       || state.Current != 0 && !state.Entries.Any(row =>
                                                           row.Id == state.Current && row.Status == EnmHuntStatus.Accepted)
                                                       || state.Boards.Count > (int)EnmSizeLimit.MaxHuntBoardLen ||
                                                       state.Boards.Select(row => row.Id).Distinct().Count() != state.Boards.Count
                                                       || state.Boards.Any(row =>
                                                           assets.Board(row.Id) is not {} config || row.Day < 0 ||
                                                           row.Columns.Count != config.Count
                                                           || row.Columns.Select(column => column.Index).Distinct().Count() !=
                                                           row.Columns.Count
                                                           || row.Columns.Any(column =>
                                                               column.Index == 0 || column.Index > config.Count || column.RefreshAt < 0 ||
                                                               column.Hunt != 0 && !config.HuntIds.Contains(column.Hunt))))
            throw new InvalidDataException("Invalid saved hunt board or quest progress");

        _state = state;
        AcceptLoadedState();
    }
}
