using Google.Protobuf;
using Lunaria.Game.Logging;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void FlushCaseChanges(ICollection<IMessage>? notifications = null)
    {
        foreach (var notification in Cases.DrainNotifications())
        {
            if (notification is SCCaseReceiveNtf received)
                RedPoints.Add((uint)ServerRedPoint.CaseNew, [received.CaseId]);

            if (notifications is null) _changes.Add(notification);
            else notifications.Add(notification);
        }

        foreach (var task in Cases.DrainTasks())
            if (Tasks.StartTask(TaskAssets.QuestMain, task) is { } started)
                _changes.Add(new SCTaskProgressUpdateNtf { UpdatedData = started, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeNew });
        RefreshGlobalUnlocks();
    }

    /// <summary>
    /// Start the quests of an ending the save already reached. Once they are done the case moves past that ending. Stages without
    /// an ending can pass before their quests are done, so all of them count.
    /// </summary>
    internal void ResumeCaseEndings()
    {
        foreach (var state in Cases.States.Values)
            foreach (var task in state.Path.Where(stage => stage == state.FinishedPhase
                         || assets.Cases.Stage(stage)?.StageAdvanceType != CaseStageAdvanceType.Publish).SelectMany(stage => assets.Cases.QuestsAfter(stage)))
                foreach (var quest in Tasks.IsFinished(TaskAssets.QuestMain, task) ? assets.Tasks.NextTasks(TaskAssets.QuestMain, task) : [task])
                    if (Tasks.StartTask(TaskAssets.QuestMain, quest) is not null)
                        Log.State("case {CaseId} ending {Stage} resumed with quest {TaskId}", state.CaseId, state.FinishedPhase, quest);
    }

    public SCCaseCluePut PutCaseClues(IReadOnlyList<ClueStatus> clues)
    {
        using var operationTime = BeginOperation();
        var response = Cases.PutClues(clues, UtcNow);
        FlushCaseChanges();
        return response;
    }

    public SCCaseClueDeduceRsp DeduceCaseClues(IReadOnlyList<ulong> clues)
    {
        using var operationTime = BeginOperation();
        var response = Cases.Deduce(clues, UtcNow);
        FlushCaseChanges();
        return response;
    }

    public SCCasePublishRsp PublishCase(ulong id)
    {
        using var operationTime = BeginOperation();
        var response = Cases.Publish(id, UtcNow);

        if (response.Result == 0 && !response.AlreadyPublished)
            GrantActivityTrust(Resources.Tables.AffinityEventType.CaseSimulation, CurrentTeamMembers());
        FlushCaseChanges();
        return response;
    }

    public SCCaseBackRsp BackCase(ulong id, EnmCaseBackType type)
    {
        using var operationTime = BeginOperation();
        var response = Cases.Back(id, type);

        if (response.Result == 0)
            foreach (var rule in assets.Unlocks.ArgEvents(GlobalEventSub.CaseBack, (ulong)type))
                GlobalEvents.Record(rule.SubType, rule.Args, 1);
        FlushCaseChanges();
        return response;
    }

    public SCCaseClueUnPutRsp UnputCaseClue(ulong id)
    {
        using var operationTime = BeginOperation();
        var response = Cases.Unput(id);
        FlushCaseChanges();
        return response;
    }

    public SCCaseMarkVideoPlayedRsp MarkCaseVideo(ulong id, uint video)
    {
        using var operationTime = BeginOperation();
        var response = Cases.MarkVideo(id, video);
        FlushCaseChanges();
        return response;
    }

    public SCCaseEvidenceDecrypted DecryptCaseEvidence(ulong id)
    {
        using var operationTime = BeginOperation();
        var response = new SCCaseEvidenceDecrypted { EvidenceId = id, Result = Cases.DecryptEvidence(id) };
        FlushCaseChanges();
        return response;
    }

    public (SCCaseClaimRewardRsp Response, RewardDelivery Delivery) ClaimCaseReward(ulong id)
    {
        using var operationTime = BeginOperation();
        var code = Cases.CheckReward(id);
        var response = new SCCaseClaimRewardRsp { Result = code, CaseId = id };
        if (code != 0) return (response, RewardDelivery.Empty);

        var rewards = assets.Cases.Rewards((uint)id);
        Cases.MarkRewardClaimed((uint)id);
        response.RewardItems.AddRange(rewards.Select(reward => new ItemIdCount { ItemId = reward.ItemId, Count = reward.Count }));
        var delivery = GrantRewards(rewards, EnmItemReason.EnmItemChangeCaseReward);
        FlushCaseChanges();
        return (response, delivery);
    }
}
