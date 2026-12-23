using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Tasks;

public sealed record PendingTaskAcceptance(uint TaskType, uint TaskId, IReadOnlyList<uint> FinishedConditions);

public sealed partial class TaskManager
{
    private readonly TrackedSortedDictionary<(uint Type, uint Id), PendingTaskAcceptance> __tracked_acceptance = [];
    [Tracked] private partial TrackedSortedDictionary<(uint Type, uint Id), PendingTaskAcceptance> _acceptance { get; }
    public IReadOnlyList<PendingTaskAcceptance> PendingAcceptance => _acceptance.Values.ToArray();

    public SCTaskAcceptInfoRsp AcceptanceData()
    {
        var reply = new SCTaskAcceptInfoRsp();
        reply.TaskAcceptInfos.AddRange(_acceptance.Values.Select(AcceptanceInfo));
        return reply;
    }

    public int ReportAcceptanceCondition(uint id, ICollection<Google.Protobuf.IMessage> notifications)
    {
        if (assets.TaskAcceptance.Condition(id) is null) return (int)EnmTextCode.EnmTextTaskAcceptCondNotFound;
        if (!assets.TaskAcceptance.ClientReport(id)) return (int)EnmTextCode.EnmTextTaskAcceptCondNotClientType;

        var related = assets.TaskAcceptance.All.Where(row => row.AcceptConditionIdList.Contains(id)).ToArray();
        var pending = related.Where(row => _acceptance.ContainsKey((row.TaskType, row.TaskId))).ToArray();

        if (pending.Length == 0)
            return (int)(related.Length > 0 &&
                         related.All(row => IsProcessing(row.TaskType, row.TaskId) || IsFinished(row.TaskType, row.TaskId)) ?
                EnmTextCode.EnmTextTaskAcceptCondAllTasksAccepted :
                EnmTextCode.EnmTextTaskAcceptCondNotInUnlockedTask);

        var additions = pending.Count(row => !_acceptance[(row.TaskType, row.TaskId)].FinishedConditions.Contains(id));

        if (_acceptance.Values.Sum(row => row.FinishedConditions.Count) + additions > (int)EnmSizeLimit.MaxTaskAcceptFinishedCondsLen)
            return (int)EnmTextCode.EnmTextTaskReqRepeatedSizeOverLimit;

        foreach (var row in pending)
        {
            var key = (row.TaskType, row.TaskId);
            var state = _acceptance[key];

            if (!state.FinishedConditions.Contains(id))
            {
                _acceptance[key] = state with { FinishedConditions = state.FinishedConditions.Append(id).Order().ToArray() };

                notifications.Add(new SCTaskAcceptInfoNtf {
                    Type = ETaskAcceptInfoNtfType.CondUpdate,
                    TaskAcceptInfos = { AcceptanceInfo(_acceptance[key]) }
                });
            }
        }
        return 0;
    }

    public int AcceptTask(uint type, uint id, ICollection<Google.Protobuf.IMessage> notifications)
    {
        if (!assets.Tasks.TaskExists(type, id)) return (int)EnmTextCode.EnmTextTaskIdNotFound;
        if (IsFinished(type, id)) return (int)EnmTextCode.EnmTextTaskIsFinished;
        if (IsProcessing(type, id)) return (int)EnmTextCode.EnmTextTaskIsProcessing;

        if (!_acceptance.TryGetValue((type, id), out var state) || !AcceptanceReady(state))
            return (int)EnmTextCode.EnmTextTaskAcceptFailed;
        if (_processing.Count >= MaxProcessing) return (int)EnmTextCode.EnmTextTaskReqRepeatedSizeOverLimit;
        if (!TryStart(type, id, bypassAcceptance: true)) return (int)EnmTextCode.EnmTextTaskAcceptFailed;

        _acceptance.Remove((type, id));

        notifications.Add(new SCTaskProgressUpdateNtf
            { UpdatedData = TaskDataOf(type, id), UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeNew });
        notifications.Add(AcceptanceRemoved(type, id));
        return 0;
    }

    public void LoadAcceptance(IReadOnlyList<PendingTaskAcceptance> saved)
    {
        if (saved.Count > (int)EnmSizeLimit.MaxTaskAcceptUnlockedTasksLen
            || saved.Sum(row => row.FinishedConditions.Count) > (int)EnmSizeLimit.MaxTaskAcceptFinishedCondsLen
            || saved.Select(row => (row.TaskType, row.TaskId)).Distinct().Count() != saved.Count)
            throw new InvalidDataException("Invalid saved task acceptance size");

        foreach (var row in saved)
        {
            var rule = assets.TaskAcceptance.Get(row.TaskType, row.TaskId);

            if (rule is null || row.FinishedConditions.Distinct().Count() != row.FinishedConditions.Count
                             || row.FinishedConditions.Any(id => !rule.AcceptConditionIdList.Contains(id)))
                throw new InvalidDataException("Invalid saved task acceptance condition");
        }
        _acceptance.Clear();
        foreach (var row in saved) _acceptance[(row.TaskType, row.TaskId)] = row;
        AcceptLoadedState();
    }

    private bool AcceptanceReady(PendingTaskAcceptance state) => assets.TaskAcceptance.Get(state.TaskType, state.TaskId)!
        .AcceptConditionIdList.All(state.FinishedConditions.Contains);

    private static TaskAcceptInfo AcceptanceInfo(PendingTaskAcceptance row) => new() {
        TaskType = row.TaskType, TaskId = row.TaskId, FinishedCondIds = { row.FinishedConditions }
    };

    private static SCTaskAcceptInfoNtf AcceptanceRemoved(uint type, uint id) => new() {
        Type = ETaskAcceptInfoNtfType.AcceptSuccess,
        RemovedTaskInfos = { new TaskIdType { TaskType = type, TaskId = id } }
    };
}
