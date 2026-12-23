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
}
