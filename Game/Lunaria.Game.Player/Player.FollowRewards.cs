using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCFollowRewardClaimRsp ClaimFollowRewards(IReadOnlyList<uint> ids)
    {
        using var operation = BeginOperation();
        var reply = new SCFollowRewardClaimRsp { Result = FollowRewards.CheckClaim(ids) };
        if (reply.Result != 0) return reply;

        FollowRewards.Claim(ids);
        var delivery = GrantRewards(ids.SelectMany(assets.FollowRewards.Reward), EnmItemReason.EnmItemChangeFollowReward);
        foreach (var message in delivery.Presentation) _changes.Add(message);
        reply.RewardIds.Add(ids);
        return reply;
    }
}
