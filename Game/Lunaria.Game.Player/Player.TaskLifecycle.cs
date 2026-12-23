using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCTaskActivateRsp ActivateQuest(uint type, uint task)
    {
        using var operation = BeginOperation();
        var code = Tasks.ActivateTask(type, task);
        if (code == 0) NotifyQuestLifecycle(type, task, EnmTaskActionUpdateType.EtaskActionUpdateTypeActivate);
        return new() { Result = code, TaskType = type, TaskId = task };
    }

    public SCTaskResetRsp ResetQuests(IReadOnlyList<TaskIdType> requested)
    {
        using var operation = BeginOperation();
        if (requested.Count == 0 || requested.Count > TaskManager.MaxProcessing
            || requested.DistinctBy(row => (row.TaskType, row.TaskId)).Count() != requested.Count)
            return new() { Result = (int)EnmTextCode.EnmTextTaskReqRepeatedSizeOverLimit };
        var reply = new SCTaskResetRsp();
        foreach (var task in requested)
        {
            var code = Tasks.ResetClientTask(task.TaskType, task.TaskId);
            reply.Results.Add(new TaskResetResult { Result = code, Task = task.Clone() });
            if (code == 0) NotifyQuestLifecycle(task.TaskType, task.TaskId, EnmTaskActionUpdateType.EtaskActionUpdateTypeReset);
        }
        return reply;
    }

    public SCTaskLocalVarUpdateRsp UpdateQuestVariable(CSTaskLocalVarUpdateReq request)
    {
        using var operation = BeginOperation();
        var code = Tasks.UpdateVariable(request.TaskType, request.TaskId, request.VarId, request.Value, request.Persist);
        return new() {
            Result = code, TaskType = request.TaskType, TaskId = request.TaskId,
            VarId = request.VarId, Value = request.Value
        };
    }

    private void NotifyQuestLifecycle(uint type, uint task, EnmTaskActionUpdateType update)
    {
        if (update == EnmTaskActionUpdateType.EtaskActionUpdateTypeReset) Map.ClearQuestSpawn(type, task);
        if (update == EnmTaskActionUpdateType.EtaskActionUpdateTypeReset && Settings.ReleaseQuest(type, task))
            _changes.Add(Settings.Query());
        _changes.Add(new SCTaskProgressUpdateNtf { UpdatedData = Tasks.TaskDataOf(type, task), UpdateType = update });
        if (TaskCollectionChanges([(type, task)]) is { } collections) _changes.Add(collections);
    }
}
