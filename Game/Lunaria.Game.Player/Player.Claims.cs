using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public (SCAchievementClaimReward Response, RewardDelivery Delivery) ClaimAchievementRewards(
        IReadOnlyList<uint> ids,
        IReadOnlyList<uint> groups
    )
    {
        using var operationTime = BeginOperation();
        RefreshAchievements();
        var claim = Achievements.PrepareClaim(ids, groups);
        if (claim.Response.Result != 0) return (claim.Response, RewardDelivery.Empty);

        Achievements.MarkClaimed(claim.Response);
        return (claim.Response, GrantRewards(claim.Rewards, EnmItemReason.EnmItemChangeAchievement));
    }

    public (int Code, uint Level, IReadOnlyList<ItemGrant> Items, RewardDelivery Delivery) ClaimBattlePassAwards(uint passId)
    {
        using var operationTime = BeginOperation();
        var code = BattlePasses.CheckOpen(passId);
        if (code != 0) return (code, 0, [], RewardDelivery.Empty);

        var levels = BattlePasses.ClaimableLevels(passId);

        if (levels.Count == 0)
            return ((int)EnmTextCode.EnmTextBattlePassLevelAward, 0, [], RewardDelivery.Empty);

        var grants = levels.SelectMany(level => BattlePasses.AwardOf(passId, level)).ToArray();
        var highest = levels[^1];
        BattlePasses.MarkAwardClaimed(passId, highest);
        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeBattlePassLevelAward);
        // Granting pass XP already sent the updated claim state.
        if (!delivery.ChangedBattlePasses.Contains(passId)) Gameplay.Publish(new BattlePassChanged(passId));

        // Both pass screens open the obtained items window from the reply. The award notice would queue a second one,
        // shown when the player leaves the screen.
        return (0, highest, grants, delivery with {
            Presentation = [.. delivery.Presentation.Where(message => message is not SCAwardShowNtf)]
        });
    }

    public RewardDelivery ClaimDailyMissionRewards()
    {
        using var operationTime = BeginOperation();
        ResetDailyMissionsIfDue();
        var deliveries = new List<RewardDelivery>();

        foreach (var reward in DailyMissions.ClaimRewards())
        {
            // Keep the team XP from each newly claimed reward.
            deliveries.Add(GrantRewards(Assets.DailyMissions.RewardItems(reward.Id), EnmItemReason.EnmItemChangeDailyMissionReward));
        }
        RefreshGlobalUnlocks();
        return RewardDelivery.Combine(deliveries);
    }

    public (int Code, IReadOnlyList<uint> Values, RewardDelivery Delivery) ClaimRegionRewards(ulong subRegionId)
    {
        using var operationTime = BeginOperation();
        var eligible = RegionProgress.EligibleRewards(subRegionId);

        if (eligible.Count == 0)
            return ((int)EnmTextCode.EnmTextSubRegionNoAvailableRewards, [], RewardDelivery.Empty);

        var values = eligible.Select(reward => reward.PrograssValue).ToArray();
        var grants = eligible.SelectMany(RegionProgress.RewardOf).ToArray();
        RegionProgress.MarkClaimed(subRegionId, values);
        return (0, values, GrantRewards(grants, EnmItemReason.EnmItemChangeRegionProgress));
    }

    public (SCSignInActivityReward Response, RewardDelivery Delivery) ClaimSignInReward(uint activityId)
    {
        using var operationTime = BeginOperation();
        var code = SignInAccessCode(activityId);
        if (code != 0) return (Managers.SignInManager.Response(code, activityId, 0, []).Response, RewardDelivery.Empty);

        RefreshSignInAttendance();
        var claim = SignIn.Claim(activityId);

        var delivery = claim.Response.Result == 0 ?
            GrantRewards(claim.Items, EnmItemReason.EnmItemChangeSigninActivity) :
            RewardDelivery.Empty;
        RefreshActivitySnapshot();
        return (claim.Response, delivery);
    }

    public (int Code, IReadOnlyList<uint> Changed, RewardDelivery Delivery) ReadGuides(IReadOnlyList<uint> ids)
    {
        using var operationTime = BeginOperation();
        var code = Guides.CheckRead(ids, IsGlobalConditionMet);
        if (code != 0) return (code, [], RewardDelivery.Empty);

        var changed = Guides.MarkRead(ids);

        if (changed.Count == 0)
            return (0, [], RewardDelivery.Empty);

        var grants = changed.SelectMany(BrowseRewardsOf).ToArray();
        return (0, changed, grants.Length > 0 ? GrantRewards(grants, EnmItemReason.EnmItemChangeGuide) : RewardDelivery.Empty);
    }

    private IReadOnlyList<ItemGrant> BrowseRewardsOf(uint guideId)
    {
        var dropId = Assets.Guides.BrowseRewardOf(guideId);
        if (dropId == 0) return [];

        if (!Assets.DropTable.Exists(dropId))
            throw new ResourceException("S_DropTable.json", $"guide {guideId} references missing reward {dropId}");

        return Assets.DropTable.Roll(dropId, RandomSources.Loot);
    }
}
