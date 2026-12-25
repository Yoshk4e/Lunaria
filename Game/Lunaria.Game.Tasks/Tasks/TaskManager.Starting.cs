using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Tasks;

public sealed partial class TaskManager
{
    [Untracked]
    private readonly HashSet<(uint Type, uint Id)> _scriptStartedTasks = ScriptStartedTasks(assets.Tasks);

    private static HashSet<(uint Type, uint Id)> ScriptStartedTasks(TaskAssets tasks)
    {
        var result = new HashSet<(uint Type, uint Id)>();
        foreach (var action in tasks.ServerTargetActions((int)ServerTarget.StartTask))
        {
            if (!TargetParameter.TryCount(action.ServerParam1, out var task) || task == 0) continue;
            var type = TargetParameter.TryCount(action.ServerParam2, out var specified) && specified != 0
                ? specified : TaskAssets.QuestMain;
            result.Add((type, task));
        }
        return result;
    }

    private IEnumerable<SCTaskProgressUpdateNtf> StartPrerequisiteTasks()
    {
        foreach (var type in SeededNamespaces)
            foreach (var id in assets.Tasks.HiddenRootsOf(type))
            {
                if (IsProcessing(type, id) || IsFinished(type, id) || _scriptStartedTasks.Contains((type, id))
                    || assets.TaskAcceptance.Get(type, id) is not null
                    || assets.Policy.UnseededTasks.GetValueOrDefault(type)?.Contains(id) == true)
                    continue;

                var actions = assets.Tasks.Actions(type, assets.Tasks.FirstStep(type, id))
                    .Select(action => assets.Tasks.Action(type, action)!).ToArray();
                if (actions.Length == 0 || actions.Any(action => action.ServerTargetType != (int)ServerTarget.CompleteTask))
                    continue;

                var required = actions.Where(action => action.Necessary).ToArray();
                var ready = required.Length > 0 ? required.All(PrerequisiteFinished) : actions.Any(PrerequisiteFinished);
                if (ready && StartTask(type, id) is { } started)
                    yield return new SCTaskProgressUpdateNtf {
                        UpdatedData = started, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeNew
                    };
            }
    }

    private bool PrerequisiteFinished(PTaskActionsTyped action)
    {
        if (!TargetParameter.TryCount(action.ServerParam1, out var task) || task == 0) return false;
        var type = TargetParameter.TryCount(action.ServerParam2, out var specified) && specified != 0
            ? specified : TaskAssets.QuestMain;
        return IsFinished(type, task);
    }
}
