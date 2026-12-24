using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Tasks;

public sealed partial class TaskManager
{
    public IEnumerable<PTaskActionsTyped> PendingClientActions(ClientTaskTarget targetType)
    {
        foreach (var task in _processing.Values.Where(state => state.IsActivated))
        {
            var step = task.CurrentStep.StepId;
            while (step != 0)
            {
                foreach (var id in assets.Tasks.Actions(task.Type, step))
                    if (assets.Tasks.Action(task.Type, id) is {} action && (ClientTaskTarget)action.TargetType == targetType)
                        yield return action;

                var saved = step == task.CurrentStep.StepId ? task.CurrentStep.Actions : null;
                if (!SavedGateHolds(task.Type, step, saved ?? new Dictionary<ulong, TaskActionState>()))
                    break;
                step = assets.Tasks.NextStep(task.Type, task.TaskId, step);
            }
        }
    }
}
