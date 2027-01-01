using Lunaria.Common.Tracking;
using Google.Protobuf;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player : TrackedObject
{
    [Untracked]
    private readonly Queue<TaskActionOutcome> _pendingTaskOutcomes = new();
    [Untracked]
    private readonly Queue<TaskProgressResult> _pendingTimeTargets = new();

    private uint __trackedGameTimeMinutes = default!;
    [Tracked]
    public partial uint GameTimeMinutes { get; private set; }

    public void LoadGameTime(uint minute)
    {
        GameTimeMinutes = minute % 1440;
    }

    /// <summary>Older saves used a clock of 0. Use the table's start time for those saves.</summary>
    public void RestoreGameTime(uint minute) =>
        LoadGameTime(minute == 0 ? assets.Starter.GameTime : minute);

    public void AdvanceGameTime(uint elapsedMinutes)
    {
        using var operationTime = BeginOperation();
        EnsureLevelBaseline();
        var previous = GameTimeMinutes;
        GameTimeMinutes = (uint)(((ulong)previous + elapsedMinutes) % 1440);

        foreach (var result in Tasks.OnGameTimeAdvanced(previous, elapsedMinutes))
        {
            _pendingTaskOutcomes.Enqueue(Settle(result));
        }
    }

    public void ClearTaskEvents()
    {
        _pendingTaskOutcomes.Clear();
        _pendingTimeTargets.Clear();
    }

    internal void RecordTaskEvent(ServerTarget target, ulong id, uint count = 1)
    {
        EnsureLevelBaseline();

        foreach (var result in Tasks.OnServerEvent(target, id, count))
        {
            _pendingTaskOutcomes.Enqueue(Settle(result));
        }
    }

    public IReadOnlyList<TaskActionOutcome> SettleServerTargets(bool arrived = false)
    {
        using var operationTime = BeginOperation();
        EnsureLevelBaseline();
        var outcomes = new List<TaskActionOutcome>();

        while (_pendingTaskOutcomes.TryDequeue(out var outcome))
            outcomes.Add(outcome);

        DrainTimeTargets(outcomes);
        RefreshTaskAcceptance(outcomes);

        var effects = new TargetEffects();

        foreach (var progress in Tasks.EvaluateServerTargets(action => EvaluateTaskTarget(action, effects, arrived)))
        {
            outcomes.Add(WithEffects(Settle(progress), effects));

            DrainTimeTargets(outcomes);
            RefreshTaskAcceptance(outcomes);

            effects = new TargetEffects();
        }
        SynchronizeLevelData();
        return outcomes;
    }

    private void DrainTimeTargets(List<TaskActionOutcome> outcomes)
    {
        // Finishing a time objective can change time again. Send that change after the step that caused it.
        while (_pendingTimeTargets.TryDequeue(out var progress))
            outcomes.Add(Settle(progress));
    }

    private static TaskActionOutcome WithEffects(TaskActionOutcome outcome, TargetEffects effects) => outcome with {
        ActionDelivery = effects.Delivery,
        ServerNotifications = outcome.ServerNotifications.Concat(effects.Notifications).ToArray()
    };

    private uint? EvaluateTaskTarget(PTaskActionsTyped action, TargetEffects effects, bool arrived = true)
    {
        var target = (ServerTarget)action.ServerTargetType;
        var command = TaskManager.IsCommand(action.ServerTargetType);
        if (TaskManager.IsPersistentCommand(action.ServerTargetType) && Tasks.HasAppliedEffect(action.TaskType, action.Id)) return 1;
        if (target == ServerTarget.ReplyLetter) return EvaluateLetterTarget(action);
        if (command)
        {
            var applied = EvaluateTaskCommand(action, effects);
            if (applied is > 0 && TaskManager.IsPersistentCommand(action.ServerTargetType))
                Tasks.MarkEffectApplied(action.TaskType, action.Id);
            return applied;
        }
        if (TryEvaluateQuestCondition(action, out var condition)) return condition;

        var hasId = TargetParameter.TryId(action.ServerParam1, out var id);
        var hasCount = TargetParameter.TryCount(action.ServerParam2, out var count);
        uint? result = null;

        switch (target)
        {
            case ServerTarget.ArriveMap:
                // Coming back to the agency enters another region of the open world than the one named by the step.
                if (hasId && Map.Phase == MapPhase.Loaded && assets.Maps.ShareLevel(Map.MapId, id)) result = 1;
                break;
            case ServerTarget.TeamLevel:
                if (hasId && id > 0 && Progress.TeamLevel >= id) result = 1;
                break;
            case ServerTarget.CompleteCaseStage:
                if (!hasId) break;

                if (Cases.IsStageFinished(id)) result = 1;
                break;
            case ServerTarget.CompleteTask:
                if (hasId && id <= uint.MaxValue
                          && Tasks.IsFinished(hasCount && count != 0 ? count : TaskAssets.QuestMain, (uint)id)) result = 1;
                break;
            case ServerTarget.WantedEvent:
                if (hasId && id <= uint.MaxValue && Wanted.IsEventComplete((uint)id)) result = 1;
                break;
            case ServerTarget.OwnHouse:
                result = (uint)Houses.Houses.Count;
                break;
            case ServerTarget.MapState:
                // server_param2 does not negate the condition: every step whose guard names world 100 with a 1 plays in
                // another world, so the negation failed those steps as soon as the player got there. It limits the guard to
                // arrivals: the step before can end while the client still waits in world 100 to travel, as in nightmares.
                if (hasId && id > 0 && Map.Phase == MapPhase.Loaded && (arrived || !hasCount || count != 1)
                    && TaskManager.MatchesMap(action.ServerParam1, Map.MapId)) result = 1;
                break;
            // Some purchase objectives name an item supplied by a collectible spawned for that step.
            case ServerTarget.BuyItem when hasId && id is > 0 and <= uint.MaxValue
                                                 && assets.Collections.IsTaskCollectionReward(action.TaskType,
                                                     assets.Tasks.TaskOfStep(action.TaskType, action.OriginStep), action.OriginStep, (uint)id):
                result = (uint)Math.Min(OwnedItemCount((uint)id), Tasks.Maximum(action.TaskType, action.Id));
                break;
            case ServerTarget.OwnItem:
                result = EvaluateCollectionTarget(action);
                break;
            case ServerTarget.CompleteDungeon:
                if (hasId && id > 0) result = Dungeons.Finishes.GetValueOrDefault(id);
                break;
            case ServerTarget.ReachGameTime:
                if (hasId && id <= 1440 && GameTimeMinutes == id % 1440) result = 1;
                break;
            // Only accepted gameplay events advance counters. Task reports and historical totals do not.
            case ServerTarget.BuyItem:
            case ServerTarget.CompleteBattle:
                break;
        }
        return result;
    }

    private void OpenTargetCase(uint caseId, TargetEffects effects)
    {
        Cases.OpenCase(caseId, UtcNow);
        FlushCaseChanges(effects.Notifications);
    }

    private sealed class TargetEffects
    {
        public RewardDelivery Delivery { get; set; } = RewardDelivery.Empty;
        public List<IMessage> Notifications { get; } = [];
    }
}
