using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCResAffinityAcceptDateTask AcceptAffinityDate(uint id)
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();
        var reply = new SCResAffinityAcceptDateTask { Id = id };
        var date = assets.Affinity.Date(id);
        var character = date is null ? null : Characters.InstanceOf(date.CharacterId);

        if (date is null || character is null) reply.Result = (int)EnmTextCode.EnmTextAffinityInvalidCharuid;
        else if (!IsAffinityDateUnlocked(date, character.InstId))
            reply.Result = (int)EnmTextCode.EnmTextTaskAcceptFailed;
        if (reply.Result != 0) return reply;

        var task = date!.DateTaskId.FirstOrDefault(value => !Tasks.IsFinished(TaskAssets.QuestMain, value));

        if (task == 0)
        {
            reply.Result = (int)EnmTextCode.EnmTextTaskIsFinished;
            return reply;
        }

        if (!Tasks.IsProcessing(TaskAssets.QuestMain, task))
        {
            if (Tasks.StartTask(TaskAssets.QuestMain, task) is not {} started)
            {
                reply.Result = (int)EnmTextCode.EnmTextTaskAcceptFailed;
                return reply;
            }
            _changes.Add(new SCTaskProgressUpdateNtf { UpdatedData = started, UpdateType = EnmTaskActionUpdateType.EtaskActionUpdateTypeNew });
        }
        var social = Affinities.Get(character!.InstId).Social;
        Affinities.SetSocial(character.InstId, social with { AcceptedDates = social.AcceptedDates.Append(id).Distinct().Order().ToArray() });
        reply.DateTaskId = task;
        RefreshLetters();
        return reply;
    }

    private bool IsAffinityDateUnlocked(PAffinityInteractionReward date, ulong uid) =>
        assets.Affinity.DateUnlocked(date.CharacterId, Affinities.Level(uid), date.Id)
        && (date.UnlockTaskId.Count == 0 || date.UnlockTaskId.Any(task => Tasks.IsFinished(TaskAssets.QuestMain, task)))
        && CheckAffinityCharacter(uid) == 0;

    private ulong UnlockedAppointmentCount() =>
        (ulong)assets.Affinity.Dates.Count(date => Characters.InstanceOf(date.CharacterId) is { } character
                                                  && IsAffinityDateUnlocked(date, character.InstId));

    private void ReconcileAffinityDates()
    {
        RefreshAffinityDay();

        foreach (var character in Characters.All)
        {
            foreach (var id in Affinities.Get(character.InstId).Social.AcceptedDates.ToArray())
            {
                var date = assets.Affinity.Date(id)!;
                var social = Affinities.Get(character.InstId).Social;
                var finished = date.DateTaskId.Where(AffinityTaskFinished).ToArray();
                var newlyFinished = finished.Except(social.CompletedDateTasks).ToArray();
                if (newlyFinished.Length == 0 && (finished.Length != date.DateTaskId.Count || social.RewardedDates.Contains(id))) continue;

                Affinities.SetSocial(character.InstId, social with {
                    CompletedDateTasks = social.CompletedDateTasks.Concat(finished).Distinct().Order().ToArray()
                });
                foreach (var task in newlyFinished) RecordAffinityMemory(character.InstId, AffinityEventType.DateTaskFinished, task);
                if (social.RewardedDates.Contains(id) || finished.Length != date.DateTaskId.Count) continue;

                social = Affinities.Get(character.InstId).Social;
                Affinities.SetSocial(character.InstId, social with { RewardedDates = social.RewardedDates.Append(id).Order().ToArray() });
                Affinities.UnlockPhoto(character.InstId, date.TaskMemoirPhotoId);
                RecordAffinityMemory(character.InstId, AffinityEventType.Souvenir, id);
                var delivery = GrantRewards(assets.Affinity.DateRewards(id), EnmItemReason.EnmItemChangeAffinityDateTaskReward);
                foreach (var notification in delivery.Presentation) _changes.Add(notification);

                _changes.Add(new SCAffinityUpdateNtf
                    { UpdateType = EnmAffinityUpdateType.Character, AffinityList = { ToAffinityInfo(character.InstId) } });
            }
        }
    }

    private void RecordAffinityMemory(ulong uid, AffinityEventType type, uint parameter = 0)
    {
        var count = Affinities.Get(uid).Visits.Memories.Count;
        Affinities.RecordMemory(uid, Characters.Get(uid)!.CharacterId, type, parameter, UtcNow);
        PublishAffinityMemories(uid, count);
    }

    private void RecordAffinityStages(ulong uid, uint beforeLevel)
    {
        var character = Characters.Get(uid)!.CharacterId;
        var before = assets.Affinity.Level(character, beforeLevel)?.Stage ?? 0;
        var after = assets.Affinity.Level(character, Affinities.Level(uid))!.Stage;
        for (var stage = before + 1; stage <= after; stage++) RecordAffinityMemory(uid, AffinityEventType.AffinityStageUp, stage);
    }
}
