using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool AffinityTaskFinished(uint id) => Tasks.Finished.Any(task => task.Id == id);

    private AffinityInfo ToAffinityInfo(ulong uid)
    {
        var state = Affinities.Get(uid);

        return new AffinityInfo {
            CharUid = uid, Level = state.Level, Exp = state.Exp, ClaimedRewardLevel = state.ClaimedLevel,
            AssistantPos = state.AssistantPos,
            TotalCompanionDays = state.Visits.CompanionDays,
            UnlockedMemoirPhotos = { state.Visits.Photos },
            CoverPhotoId = state.Social.CoverPhoto,
            CompletedDateTaskIds = { state.Social.CompletedDateTasks },
            InviteLocationList = {
                state.Social.Invites.Select(row => new AffinityInviteLocationInfo {
                    LocationId = row.Location, InviteCnt = row.Count, ScenarioIds = { row.Scenarios }
                })
            },
            RedPointInfo = new AffinityRedPointInfo {
                CompletedCoupleActionIds = { state.Visits.CompletedActions },
                ReadStage = state.Social.ReadStage,
                ReadIntelIds = { state.Social.ReadIntel },
                ReadVoiceIds = { state.Social.ReadVoices },
                ReadMemoirPhotos = { state.Social.ReadPhotos },
                ReadMemoirEvents = { state.Visits.Memories.Where(row => row.IsRead).Select(row => row.Id) }
            },
            TotalGiftCount = state.TotalGifts, RemainingDayGiftCnt = Affinities.RegularRemaining(uid),
            RemainingExtraDayGiftCnt = state.ExtraGifts
        };
    }

    public SCResAffinityInfo AffinityData()
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();
        return CreateAffinityData();
    }

    private SCResAffinityInfo CreateAffinityData() => new() {
        Result = 0,
        AffinityList = {
            Characters.All.Where(character => assets.Affinity.Level(character.CharacterId, 1) is not null)
                .Select(character => ToAffinityInfo(character.InstId))
        },
        TotalRemainingDayGiftCnt = Affinities.RemainingGifts,
        DailyInviteRemainingCnt = Affinities.RemainingInvites,
        TaskGiftQuotaList =
            { Affinities.Save.TaskQuotas.Select(quota => new TaskGiftQuotaEntry { CharId = quota.CharacterId, Cnt = quota.Count }) }
    };

    private void GainCharacterAffinity(ulong uid, ulong amount)
    {
        RefreshAffinityDay();
        var character = Characters.Get(uid)!;
        var before = Affinities.Level(uid);
        var value = Affinities.Gain(uid, character.CharacterId, amount, AffinityTaskFinished);
        RecordAffinityStages(uid, before);
        _changes.Add(new SCAffinityUpdateNtf { UpdateType = EnmAffinityUpdateType.Character, AffinityList = { ToAffinityInfo(uid) } });
        if (value.Level > before) RecordProgress(assets.Unlocks.CountEvents(GlobalEventSub.AffinityLevelUp), value.Level - before);
        RefreshGlobalUnlocks();
        RefreshLetters();
    }

    private int CheckAffinityCharacter(ulong uid)
    {
        if (Characters.Get(uid) is not {} character) return (int)EnmTextCode.EnmTextAffinityInvalidCharuid;
        if (assets.Affinity.Level(character.CharacterId, 1) is null) return (int)EnmTextCode.EnmTextAffinityLeadCharuid;

        return assets.Affinity.Unlocked(character.CharacterId, IsGlobalConditionMet) ? 0 : (int)EnmTextCode.EnmTextInvalidArgs;
    }

    internal void RefreshAffinityDay()
    {
        var changed = Affinities.AdvanceDay(UtcNow);

        foreach (var character in Characters.All.Where(row => assets.Affinity.Level(row.CharacterId, 1) is not null))
        {
            var memories = Affinities.Get(character.InstId).Visits.Memories.Count;
            changed |= Affinities.ObserveMeeting(character.InstId, character.CharacterId, UtcNow);
            PublishAffinityMemories(character.InstId, memories);
        }
        if (!changed) return;

        var data = CreateAffinityData();

        _changes.Add(new SCAffinityInfoUpdateNtf {
            AffinityList = { data.AffinityList }, TotalRemainingDayGiftCnt = data.TotalRemainingDayGiftCnt,
            DailyInviteRemainingCnt = data.DailyInviteRemainingCnt, TaskGiftQuotaList = { data.TaskGiftQuotaList }
        });
    }
}
