using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void RecordWantedRoomClear()
    {
        var entry = assets.Wanted.Entry(Wanted.CurrentEntryId)!;
        var poster = assets.Wanted.Poster(entry.WantedPosterId)!;
        var rules = assets.Unlocks.WantedRoomClearEvents(poster.WantedMode, Wanted.CurrentEventId);
        if (rules.Count > 0) RecordProgress(rules, 1);
    }

    public SCWantedAwardRefreshRsp RefreshWantedAward(uint wantedId, uint awardId, ulong uid)
    {
        using var operation = BeginOperation();
        if (Battles.Current is not null) return new() { Result = (int)EnmTextCode.EnmTextWrongParam, WantedId = wantedId };

        var before = Wanted.ToResource();
        var result = Wanted.RefreshAward(wantedId, awardId, uid);
        if (result == 0) Gameplay.Publish(new Gameplay.WantedResourcesChanged(before));

        return new() {
            Result = result, WantedId = wantedId,
            AwardList = { result == 0 ? Wanted.ToInsideData()!.StepData.AwardList.Where(award => award.Uid == uid) : [] }
        };
    }

    public SCWantedTalentRsp WantedTalents()
    {
        using var operation = BeginOperation();
        return Wanted.Talents();
    }

    private void NotifyWantedTalent(uint id)
    {
        var tree = Wanted.TalentData(id);
        _changes.Add(new SCWantedTalentPointNtf { TalentId = id, Points = tree.Points, PointsUsed = tree.PointsUsed });
    }

    private void GrantWantedTalentPoints(uint id, uint count)
    {
        Wanted.AddTalentPoints(id, count);
        NotifyWantedTalent(id);
    }

    public SCWantedTalentActiveRsp ActivateWantedTalent(uint id)
    {
        using var operation = BeginOperation();
        var result = Wanted.ActivateTalent(id);
        if (result == 0)
        {
            NotifyWantedTalent(assets.WantedProgress.Node(id)!.TreeId);
            RefreshAchievements();
        }
        return new() { Result = result, NodeId = id };
    }

    public SCWantedTalentResetRsp ResetWantedTalent(uint id)
    {
        using var operation = BeginOperation();
        var result = Wanted.ResetTalent(id);
        return new() { Result = result, Talent = result == 0 ? Wanted.TalentData(id) : null };
    }

    private void RefreshWantedCredit() => Wanted.RefreshWeek(Progress.EarnedWorldLevel, UtcNow);

    private void NotifyWantedCredit()
    {
        var data = Wanted.CreditData();

        _changes.Add(new SCWantedCreditUpdateNtf {
            WeeklyCredit = data.WeeklyCredit, CreditMaxWeek = data.CreditMaxWeek,
            CreditClaimed = { data.CreditClaimed }, CreditGroupId = data.CreditGroupId
        });
    }

    private void GrantWantedCredit(uint count)
    {
        RefreshWantedCredit();
        Wanted.AddWeeklyCredit(count);
        NotifyWantedCredit();
    }

    public SCWantedCreditData WantedCredit()
    {
        using var operation = BeginOperation();
        RefreshWantedCredit();
        return Wanted.CreditData();
    }

    public (int Result, IReadOnlyList<uint> Claimed, RewardDelivery Delivery) ClaimWantedCredit(uint? id)
    {
        using var operation = BeginOperation();
        RefreshWantedCredit();
        var requested = id is {} value ? new[] { value } : Wanted.ClaimableCredit;
        var (result, grants) = Wanted.ClaimCredit(requested);
        if (result != 0) return (result, [], RewardDelivery.Empty);

        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeNormal);
        NotifyWantedCredit();
        return (0, requested, delivery);
    }
}
