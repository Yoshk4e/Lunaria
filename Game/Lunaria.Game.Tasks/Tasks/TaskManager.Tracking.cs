using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Tasks;

public sealed record TrackedTaskSelection(ulong WorldId, uint TaskType, uint TaskId);

public sealed partial class TaskManager
{
    private readonly TrackedSortedDictionary<ulong, TrackedTaskSelection> __tracked_trackedTasks = [];
    [Tracked] private partial TrackedSortedDictionary<ulong, TrackedTaskSelection> _trackedTasks { get; }
    public IReadOnlyList<TrackedTaskSelection> TrackedTasks => _trackedTasks.Values.ToArray();

    public SCTaskTrackDataRsp TrackingData()
    {
        var reply = new SCTaskTrackDataRsp();

        reply.Tracked.AddRange(_trackedTasks.Values.Select(row => new TaskTrackData {
            WorldMapId = row.WorldId,
            Task = new TaskIdType { TaskType = row.TaskType, TaskId = row.TaskId }
        }));
        return reply;
    }

    public int TrackTask(ulong worldId, TaskIdType? task)
    {
        var code = ValidateTrackingTarget(worldId, task);
        if (code != 0) return code;

        // Lua handles this code without a popup when a task completes before the request arrives.
        if (!IsProcessing(task!.TaskType, task.TaskId)) return (int)EnmTextCode.EnmTextTaskNotProcessing;

        if (!_trackedTasks.ContainsKey(worldId) && _trackedTasks.Count >= (int)EnmSizeLimit.MaxTrackedTasksLen)
            return (int)EnmTextCode.EnmTextTaskReqRepeatedSizeOverLimit;

        _trackedTasks[worldId] = new(worldId, task.TaskType, task.TaskId);
        return 0;
    }

    public int CancelTrackedTask(ulong worldId, TaskIdType? task)
    {
        var code = ValidateTrackingTarget(worldId, task);
        if (code != 0) return code;

        // The client can show a task the server does not track, since it drops a refused track request silently when the task
        // has just completed. Any error here raises a popup and leaves that task tracked on the client.
        if (_trackedTasks.TryGetValue(worldId, out var tracked) && tracked.TaskType == task!.TaskType && tracked.TaskId == task.TaskId)
            _trackedTasks.Remove(worldId);
        return 0;
    }

    public void LoadTracking(IReadOnlyList<TrackedTaskSelection> saved)
    {
        if (saved.Count > (int)EnmSizeLimit.MaxTrackedTasksLen || saved.Select(row => row.WorldId).Distinct().Count() != saved.Count
                                                               || saved.Any(row => ValidateTrackingTarget(row.WorldId,
                                                                   new TaskIdType { TaskType = row.TaskType, TaskId = row.TaskId }) != 0))
            throw new InvalidDataException("Invalid saved task tracking");

        _trackedTasks.Clear();
        // Finished selections are kept: TaskNav uses them to find the next task on login.
        foreach (var row in saved) _trackedTasks[row.WorldId] = row;
        AcceptLoadedState();
    }

    private int ValidateTrackingTarget(ulong worldId, TaskIdType? task)
    {
        if (assets.Worlds.ParentWorld(worldId) != worldId) return (int)EnmTextCode.EnmTextWrongParam;

        if (task is null || task.TaskType != TaskAssets.QuestMain || task.TaskId == 0)
            return (int)EnmTextCode.EnmTextTaskIdInvalid;

        return assets.Tasks.TaskExists(task.TaskType, task.TaskId) ? 0 : (int)EnmTextCode.EnmTextTaskIdNotFound;
    }
}
