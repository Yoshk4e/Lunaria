using Lunaria.Common.Tracking;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked] private bool _reconcilingHunts;

    public SCHuntBookQueryRsp HuntBookData()
    {
        using var operation = BeginOperation();
        RefreshHuntProgress();
        return new() { Book = Hunts.Book() };
    }

    public SCHuntBoardQueryRsp HuntBoardData(uint board)
    {
        using var operation = BeginOperation();
        if (assets.Hunts.Board(board) is null) return new() { Result = (int)EnmTextCode.EnmTextHuntBoardConfNotFound };

        return new() { Board = HuntManager.ToProto(Hunts.RefreshBoard(board, UtcNow, RandomSources.Loot)) };
    }

    public SCHuntAcceptRsp AcceptHunt(CSHuntAcceptReq request)
    {
        using var operation = BeginOperation();

        if (request.AcceptType == EnmHuntAcceptType.Board && assets.Hunts.Board(request.BoardId) is not null)
            Hunts.RefreshBoard(request.BoardId, UtcNow, RandomSources.Loot);

        var reply = new SCHuntAcceptRsp {
            HuntId = request.HuntId, BoardId = request.BoardId, AcceptType = request.AcceptType,
            Result = Hunts.CheckAccept(request.HuntId, request.AcceptType, request.BoardId)
        };
        if (reply.Result != 0) return reply;

        var previous = Hunts.Entry(request.HuntId);
        var repeat = previous?.Status == EnmHuntStatus.Completed;

        var stage = repeat ?
            assets.Hunts.Hunt(request.HuntId)!.StageIdList.First() :
            previous?.Stage ?? assets.Hunts.Hunt(request.HuntId)!.StageIdList.First();
        reply.Result = HuntTaskCapacity(stage);
        if (reply.Result != 0) return reply;

        if (repeat)
            foreach (var node in assets.Hunts.Nodes(request.HuntId))
                Tasks.ResetTask(node.TaskType, node.TaskId);
        Hunts.Accept(request.HuntId, request.BoardId, UtcNow);
        RefreshHuntProgress();
        if (request.BoardId != 0) NotifyHuntBoard(request.BoardId);
        reply.Entry = HuntManager.ToProto(Hunts.Entry(request.HuntId)!);
        reply.CurHuntId = Hunts.Save.Current;
        return reply;
    }

    public SCHuntActivateRsp ActivateHunt(uint id)
    {
        using var operation = BeginOperation();
        return new() { HuntId = id, Result = Hunts.Activate(id) };
    }

    public SCHuntGiveUpRsp GiveUpHunt(uint id)
    {
        using var operation = BeginOperation();
        var code = Hunts.GiveUp(id);

        if (code == 0)
        {
            foreach (var node in Hunts.Entry(id)!.Nodes.Where(row => row.Status == EnmHuntNodeStatus.Active))
                CancelHuntTask(assets.Hunts.Node(node.Id));
            NotifyHuntEntry(id);
        }
        return new() { HuntId = id, Result = code };
    }

    public SCHuntUnlockStageRsp UnlockHuntStage(uint id, uint stage)
    {
        using var operation = BeginOperation();
        var code = Hunts.CheckUnlock(id, stage);
        if (code == 0) code = HuntTaskCapacity(stage);
        if (code != 0) return new() { Result = code };

        Hunts.Unlock(id, stage);
        RefreshHuntProgress();
        return new() { Entry = HuntManager.ToProto(Hunts.Entry(id)!) };
    }

    public SCHuntBoardColumnSpeedUpRsp SpeedUpHuntBoard(uint board, uint column)
    {
        using var operation = BeginOperation();
        if (assets.Hunts.Board(board) is null) return new() { Result = (int)EnmTextCode.EnmTextHuntBoardConfNotFound, BoardId = board };

        Hunts.RefreshBoard(board, UtcNow, RandomSources.Loot);
        var code = Hunts.CheckSpeedUp(board, column);
        if (code != 0) return new() { Result = code, BoardId = board };

        var cost = assets.Hunts.SpeedCost(Hunts.SpeedUps(board) + 1)!;

        code = Purchase([], [(checked((int)cost.RefreshCostMoney[0]), cost.RefreshCostMoney[1])],
            () => {
                Hunts.SpeedUp(board, column, UtcNow);
                return 0;
            });
        var updated = Hunts.RefreshBoard(board, UtcNow, RandomSources.Loot);

        return new() {
            Result = code, BoardId = board, Column = code == 0 ? HuntManager.ToProto(updated.Columns.Single(row => row.Index == column)) : null
        };
    }

    private int HuntTaskCapacity(uint stage)
    {
        var count = assets.Hunts.Stage(stage)!.NodeIdList.Select(assets.Hunts.Node).Count(node =>
            !Tasks.IsProcessing(node.TaskType, node.TaskId) && !Tasks.IsFinished(node.TaskType, node.TaskId));
        return Tasks.ProcessingCount + count > TaskManager.MaxProcessing ? (int)EnmTextCode.EnmTextHuntEntryStatusInvalid : 0;
    }

    private void CancelHuntTask(PHuntNodeTable node)
    {
        if (Tasks.CancelTask(node.TaskType, node.TaskId) is {} removed)
            _changes.Add(new SCTaskProgressUpdateNtf
                { UpdatedData = removed, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeRemoved });
    }

    private void NotifyHuntEntry(uint id) => _changes.Add(new SCHuntEntryUpdateNtf
        { UpdateType = EnmHuntUpdateType.Update, HuntEntries = { HuntManager.ToProto(Hunts.Entry(id)!) } });

    private void NotifyHuntBoard(uint id) => _changes.Add(new SCHuntBoardColumnUpdateNtf {
        BoardId = id, UpdateType = EnmHuntUpdateType.Update,
        Columns = { HuntManager.ToProto(Hunts.RefreshBoard(id, UtcNow, RandomSources.Loot)).Columns }
    });

    internal void RefreshHuntProgress()
    {
        if (_reconcilingHunts) return;

        _reconcilingHunts = true;

        try
        {
            var before = Hunts.Save.Entries.ToDictionary(row => row.Id, HuntManager.ToProto);
            var completed = Hunts.Reconcile(Tasks.IsFinished);

            foreach (var entry in Hunts.Save.Entries)
            {
                foreach (var node in entry.Nodes.Where(row => row.Status == EnmHuntNodeStatus.Abandoned))
                    CancelHuntTask(assets.Hunts.Node(node.Id));

                if (entry.Status == EnmHuntStatus.Accepted)
                    foreach (var node in entry.Nodes.Where(row => row.Status == EnmHuntNodeStatus.Active)
                                 .Select(row => assets.Hunts.Node(row.Id)))
                        if (Tasks.StartTask(node.TaskType, node.TaskId) is {} started)
                            _changes.Add(new SCTaskProgressUpdateNtf
                                { UpdatedData = started, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeNew });
                if (!before.TryGetValue(entry.Id, out var previous) || !previous.Equals(HuntManager.ToProto(entry))) NotifyHuntEntry(entry.Id);
            }

            foreach (var id in completed)
            {
                var delivery = GrantRewards(assets.Hunts.Rewards(id), EnmItemReason.EnmItemChangeTask);
                foreach (var message in delivery.Presentation) _changes.Add(message);

                RecordProgress(
                    assets.Unlocks.CountEvents(GlobalEventSub.HuntFinishIncr)
                        .Concat(assets.Unlocks.ArgEvents(GlobalEventSub.HuntFinishIncr, id)), 1);
            }

            if (completed.Count > 0)
                foreach (var board in Hunts.Save.Boards.Where(board => assets.Hunts.Board(board.Id)!.HuntIds.Any(completed.Contains)))
                    if (board.Columns.Any(column => column.Hunt == 0 && column.RefreshAt <= UtcNow.ToUnixTimeSeconds()))
                        NotifyHuntBoard(board.Id);
        }
        finally
        {
            _reconcilingHunts = false;
        }
    }
}
