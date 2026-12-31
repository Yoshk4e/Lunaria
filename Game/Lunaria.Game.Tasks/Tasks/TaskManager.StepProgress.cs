namespace Lunaria.Game.Tasks;

public sealed partial class TaskManager
{
    public bool HasReachedStep(uint type, uint taskId, ulong step) =>
        CheckStepProgress(type, taskId, step, includeCurrent: true);

    public bool HasPassedStep(uint type, uint taskId, ulong step) =>
        CheckStepProgress(type, taskId, step, includeCurrent: false);

    public bool HasPassedStep(uint type, ulong step) => HasPassedStep(type, assets.Tasks.TaskOfStep(type, step), step);

    private bool CheckStepProgress(uint type, uint taskId, ulong step, bool includeCurrent)
    {
        if (IsFinished(type, taskId)) return assets.Tasks.StepIndex(type, taskId, step) >= 0;
        if (!_processing.TryGetValue((type, taskId), out var task)) return false;

        var order = assets.Tasks.CompareSteps(type, taskId, task.CurrentStep.StepId, step);
        return order is > 0 || includeCurrent && order == 0;
    }
}
