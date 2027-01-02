using Google.Protobuf;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Tasks;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

public sealed record TaskActionOutcome(
    TaskProgressResult Progress,
    RewardDelivery Delivery,
    IReadOnlyList<SCCaseReceiveNtf> CaseNotifications
)
{
    public RewardDelivery ActionDelivery { get; init; } = RewardDelivery.Empty;
    public IReadOnlyList<IMessage> ServerNotifications { get; init; } = [];
    public IReadOnlyList<IMessage> Notifications { get; init; } = [];

    // Send effects before the task-action reply and progress after it.
    public IEnumerable<IMessage> EffectNotifications => ServerNotifications.Concat(ActionDelivery.Presentation);
    public IEnumerable<IMessage> AllNotifications => EffectNotifications.Concat(Notifications);
}

public sealed partial class Player
{
    public (int Code, TaskActionOutcome? Outcome) ReportTaskAction(uint taskType, ulong actionId, uint progress)
    {
        using var operationTime = BeginOperation();
        EnsureLevelBaseline();
        var effects = new TargetEffects();

        var (code, result) = Tasks.ReportAction(taskType, actionId, progress,
            Map.Phase == MapPhase.Loaded ? Map.MapId : null,
            action => EvaluateTaskTarget(action, effects, arrived: false));

        if (code != 0 || result is null)
            return (code, null);

        return (0, WithEffects(Settle(result), effects));
    }

    /// <param name="settleMarkers">
    /// False after a client action report: the EmptyAction delay of the step that just became current is the client's
    /// to run, and completing it here moved the player before the scenario covered the screen.
    /// </param>
    /// <param name="arrived">True only when the client finished entering the map, not when it asks for its tasks again.</param>
    public IReadOnlyList<TaskActionOutcome> SettleMapArrival(ulong mapId, bool settleMarkers = true, bool arrived = false)
    {
        using var operationTime = BeginOperation();
        EnsureLevelBaseline();
        var outcomes = Tasks.OnMapEntered(mapId, settleMarkers).Select(Settle).ToList();
        // Resolve dependent quests before FinEnterMap. Lua uses its TaskData snapshot to resume the story.
        outcomes.AddRange(SettleServerTargets(arrived));
        SynchronizeLevelData();
        ReconcileTemporaryTeam(initializeMapTeam: true);
        return outcomes;
    }

    private TaskActionOutcome Settle(TaskProgressResult result)
    {
        var cases = new List<SCCaseReceiveNtf>();

        var grants = new List<ItemGrant>();
        var notifications = new List<IMessage>();
        if (result.Recorded && result.TaskCompleted) ReconcileAffinityDates();
        ApplyTaskEnvironment(result, notifications);

        var rewardId = Assets.Tasks.RewardDrop(result.TaskType, result.TaskId);
        var paysCompletion = result.TaskCompleted && result.Recorded && rewardId != 0;

        if (paysCompletion)
        {
            // Quest rewards are rows of the general drop table. UI previews include tasks with no payout, so they are
            // only a fallback for a reward ID that no table defines.
            grants.AddRange(Assets.Drops.Exists(rewardId) ? Assets.Drops.Bundle(rewardId)
                : Assets.DropTable.Exists(rewardId) ? Assets.DropTable.Roll(rewardId, RandomSources.Loot)
                : Assets.Tasks.RewardItems(result.TaskType, result.TaskId));
        }

        var delivery = GrantRewards(grants, paysCompletion ? EnmItemReason.EnmItemChangeTask : default);
        return CreateTaskOutcome(result, delivery, cases) with { ServerNotifications = notifications };
    }

    public void InstallQuestGates()
    {
        using var operationTime = BeginOperation();
        Progress.QuestGate = taskId => Tasks.IsFinished(TaskAssets.QuestMain, taskId);
        Tasks.RolePosition = () => new TaskSavePosition(Map.MapId, Map.Position.X, Map.Position.Y, Map.Position.Z);
        Wanted.IsConditionMet = IsGlobalConditionMet;
        Dungeons.IsConditionMet = IsGlobalConditionMet;
    }

    public bool IsQuestMainFinished(uint taskId) => Tasks.IsFinished(TaskAssets.QuestMain, taskId);
}
