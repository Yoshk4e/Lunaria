using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private uint? EvaluateTaskCommand(PTaskActionsTyped action, TargetEffects effects) => (ServerTarget)action.ServerTargetType switch {
        ServerTarget.GiveItems => GiveTaskItems(action, effects),
        ServerTarget.TakeItems => TakeTaskItems(action),
        ServerTarget.OpenCase or ServerTarget.GiveClue or ServerTarget.GiveEvidence
            or ServerTarget.DecryptEvidence or ServerTarget.AdvanceCaseStage or ServerTarget.HideCase => ApplyCaseTarget(action, effects),
        ServerTarget.StartTask => StartTargetQuest(action, effects),
        ServerTarget.ResetTask => ResetTargetQuest(action, effects),
        ServerTarget.SetSavepoint => SetTaskSavepoint(action),
        ServerTarget.PrepareMapSpawn => Map.PrepareQuestSpawn(TaskSpawnPoint.Parse(action)) == 0 ? 1u : null,
        ServerTarget.DisableSettings or ServerTarget.RestoreSettings => ApplyQuestSettings(action, effects),
        ServerTarget.GrantAffinityGiftQuota => GrantTaskAffinityQuota(action, effects),
        _ => null
    };

    private uint? GiveTaskItems(PTaskActionsTyped action, TargetEffects effects)
    {
        if (!TargetParameter.TryItems(action.ServerParam1, out var items) || items.Any(item => !assets.Items.Exists(item.ItemId)))
            return null;
        effects.Delivery = GrantRewards(items, EnmItemReason.EnmItemChangeTaskActionAdd);
        return 1;
    }

    private uint? TakeTaskItems(PTaskActionsTyped action)
    {
        if (!TargetParameter.TryItems(action.ServerParam1, out var costs) || costs.Any(item => !assets.Items.Exists(item.ItemId)))
            return null;
        var items = costs.Where(item => assets.Items.MoneyTypeOf(item.ItemId) is null).ToArray();
        var prices = costs.Where(item => assets.Items.MoneyTypeOf(item.ItemId) is not null)
            .Select(item => (assets.Items.MoneyTypeOf(item.ItemId)!.Value, (long)item.Count)).ToArray();
        return Purchase(items, prices, () => 0, EnmItemReason.EnmItemChangeTaskActionCost) == 0 ? 1u : null;
    }

    private uint? StartTargetQuest(PTaskActionsTyped action, TargetEffects effects)
    {
        if (!TargetParameter.TryCount(action.ServerParam1, out var id) || id == 0) return null;
        var type = TargetParameter.TryCount(action.ServerParam2, out var configured) && configured != 0 ? configured : TaskAssets.QuestMain;
        if (!assets.Tasks.TaskExists(type, id)) return null;
        if (Tasks.StartTask(type, id) is { } started)
            effects.Notifications.Add(new SCTaskProgressUpdateNtf { UpdatedData = started, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeNew });
        return Tasks.IsProcessing(type, id) || Tasks.IsFinished(type, id) ? 1u : null;
    }

    private uint? ResetTargetQuest(PTaskActionsTyped action, TargetEffects effects)
    {
        if (!TargetParameter.TryCount(action.ServerParam1, out var id) || id == 0
            || !TargetParameter.TryCount(action.ServerParam2, out var type) || !assets.Tasks.TaskExists(type, id)
            || !TargetParameter.TryCount(action.ServerParam3, out var active) || active > 1) return null;
        if (active == 1 && assets.Tasks.Definition(type, id)!.Resettable == 0) return FinishTargetQuest(type, id);
        if (!Tasks.IsProcessing(type, id) && Tasks.ProcessingCount >= TaskManager.MaxProcessing) return null;
        var existed = Tasks.IsProcessing(type, id) || Tasks.IsFinished(type, id);
        Tasks.ResetTask(type, id);
        Map.ClearQuestSpawn(type, id);
        if (Settings.ReleaseQuest(type, id)) effects.Notifications.Add(Settings.Query());
        if (Tasks.StartTask(type, id) is null) return null;
        Tasks.SetActivation(type, id, active == 1);
        effects.Notifications.Add(new SCTaskProgressUpdateNtf {
            UpdatedData = Tasks.TaskDataOf(type, id),
            UpdateType = existed ? EnmTaskActionUpdateType.EtaskActionUpdateTypeReset : EnmTaskActionUpdateType.EtaskActionUpdateTypeNew
        });
        if (TaskCollectionChanges([(type, id)]) is { } collections) effects.Notifications.Add(collections);
        return 1;
    }

    /// <summary>
    /// With a 1, the command closes a quest that cannot be reset: the case quest an ending branches off from, or the scene
    /// before it. Restarting those would send the player back to the beginning of the case.
    /// </summary>
    private uint? FinishTargetQuest(uint type, uint id)
    {
        if (Tasks.FinishTask(type, id) is { } finished) _pendingTimeTargets.Enqueue(finished);
        return Tasks.IsFinished(type, id) ? 1u : null;
    }

    private uint? SetTaskSavepoint(PTaskActionsTyped action) =>
        TargetParameter.TryId(action.ServerParam2, out var savepoint) && Map.SetQuestSavepoint(savepoint) == 0 ? 1u : null;

    private uint? ApplyQuestSettings(PTaskActionsTyped action, TargetEffects effects)
    {
        if (!TargetParameter.TryIds(action.ServerParam1, out var ids) || ids.Any(id => id > uint.MaxValue)) return null;
        var step = assets.Tasks.StepOfAction(action.TaskType, action.Id);
        var task = assets.Tasks.TaskOfStep(action.TaskType, step);
        if (task == 0) return null;
        if ((ServerTarget)action.ServerTargetType == ServerTarget.DisableSettings)
        {
            if (Settings.OverrideForQuest(action.TaskType, task, ids.Select(id => (uint)id).ToArray()) != 0) return null;
        } else Settings.ReleaseQuest(action.TaskType, task);
        effects.Notifications.Add(Settings.Query());
        return 1;
    }
}
