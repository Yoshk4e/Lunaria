using Lunaria.Game.Logging;
using Msg;

namespace Lunaria.Game.Tasks;

public sealed partial class TaskManager
{
    public IReadOnlyList<TaskData> RollbackTransientActions()
    {
        var result = new List<TaskData>();

        foreach (var state in _processing.Values.ToArray())
        {
            var actions = state.CurrentStep.Actions.Select(pair => (pair.Key, pair.Value.Progress, pair.Value.MaxProgress));
            var step = AdoptStep(state.Type, state.CurrentStep.StepId, actions);
            _processing[(state.Type, state.TaskId)] = state with { CurrentStep = step };

            foreach (var id in assets.Tasks.Actions(state.Type, step.StepId))
                if (!assets.Tasks.IsServerSaved(state.Type, id))
                    _reportedTargets.Remove((state.Type, id));
            result.Add(ToTaskData(_processing[(state.Type, state.TaskId)]));
        }
        // Applied effects survive rollback, including grants whose activation report is transient.
        return result;
    }

    /// <summary>
    /// The client rebuilds quests at login and cannot resume a step whose setup came from earlier unsaved steps, such as a
    /// running battle. Return to the save point that Lua GetTaskSaveStep selects, with the positions where the role reached them.
    /// </summary>
    public IReadOnlyList<TaskSavePosition> ResumeFromSavePoints()
    {
        var positions = new List<TaskSavePosition>();

        foreach (var state in _processing.Values.ToArray())
        {
            var current = state.CurrentStep.StepId;
            var saved = SavePoint(state.Type, state.TaskId, current);

            // The role stays on its saved map, so a save point on another map would strand it.
            if (saved == current || !SharesMap(state.Type, current, saved)) continue;

            _processing[(state.Type, state.TaskId)] = state with { CurrentStep = FreshStep(state.Type, saved) };
            Log.State("task {TaskType} {TaskId} resumed at save point {SavedStep} instead of {StepId}",
                state.Type, state.TaskId, saved, current);
            if (state.SavePosition is { } position) positions.Add(position);
        }
        return positions;
    }

    public void LoadSavePosition(uint type, uint task, TaskSavePosition position)
    {
        if (_processing.TryGetValue((type, task), out var state))
            _processing[(type, task)] = state with { SavePosition = position };
    }

    private bool IsSavePoint(uint type, ulong step) =>
        assets.Tasks.Actions(type, step).Any(action => assets.Tasks.IsServerSaved(type, action));

    private ulong SavePoint(uint type, uint task, ulong current)
    {
        var steps = assets.Tasks.Steps(type, task);
        var index = assets.Tasks.StepIndex(type, task, current);

        while (index > 0 && !IsSavePoint(type, steps[index]))
            index--;

        return index < 0 ? current : steps[index];
    }

    private bool SharesMap(uint type, ulong left, ulong right)
    {
        var leftMaps = StepMaps(type, left);
        var rightMaps = StepMaps(type, right);
        return leftMaps.Count == 0 || rightMaps.Count == 0 || leftMaps.Overlaps(rightMaps);
    }

    private HashSet<ulong> StepMaps(uint type, ulong step) => assets.Tasks.Actions(type, step)
        .Select(action => (ulong)(assets.Tasks.Action(type, action)?.MapId ?? 0)).Where(map => map != 0).ToHashSet();
}
