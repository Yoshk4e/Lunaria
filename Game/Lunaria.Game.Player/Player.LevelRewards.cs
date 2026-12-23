using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private bool LevelRewardTaskFinished(uint task) => Tasks.IsFinished(TaskAssets.QuestMain, task);

    internal void SettleLevelMilestones()
    {
        if (!HasActiveRole || !IsSystemUnlocked((uint)SystemFunction.LevelRewardUI)) return;

        var rewards = PlayerLevelRewards.Claimable(Progress.TeamLevel, LevelRewardTaskFinished, milestones: true);
        if (rewards.Count == 0) return;

        DeliverLevelRewards(rewards);
    }

    private void DeliverLevelRewards(IReadOnlyList<PlayerLevelReward> rewards)
    {
        var code = PlayerLevelRewards.CheckClaim(rewards);
        if (code != 0) throw new InvalidOperationException($"Player level reward settlement rejected: {code}");

        PlayerLevelRewards.Claim(rewards);
        var delivery = GrantRewards(rewards.SelectMany(row => row.Rewards), EnmItemReason.EnmItemChangePlayerLevelReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
    }

    public SCPlayerLevelRewardDataRsp PlayerLevelRewardData()
    {
        using var operation = BeginOperation();
        if (!IsSystemUnlocked((uint)SystemFunction.LevelRewardUI)) return new() { Result = (int)EnmTextCode.EnmTextNotUnlock };

        SettleLevelMilestones();
        return PlayerLevelRewards.Query(Progress.TeamLevel, LevelRewardTaskFinished);
    }

    public SCPlayerLevelRewardClaimRsp ClaimPlayerLevelRewards()
    {
        using var operation = BeginOperation();
        if (!IsSystemUnlocked((uint)SystemFunction.LevelRewardUI)) return new() { Result = (int)EnmTextCode.EnmTextNotUnlock };

        SettleLevelMilestones();
        var rewards = PlayerLevelRewards.Claimable(Progress.TeamLevel, LevelRewardTaskFinished, milestones: false);
        var code = PlayerLevelRewards.CheckClaim(rewards);
        if (code != 0) return new() { Result = code };

        DeliverLevelRewards(rewards);
        return new() { ClaimedLevels = { rewards.Select(row => row.Level) } };
    }
}
