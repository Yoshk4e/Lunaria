using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record AchievementClaim(SCAchievementClaimReward Response, IReadOnlyList<ItemGrant> Rewards);

public sealed partial class AchievementManager
{
    public AchievementClaim PrepareClaim(IReadOnlyList<uint> ids, IReadOnlyList<uint> groups)
    {
        var claimedIds = new List<uint>();
        var claimedGroups = new List<uint>();
        var result = 0;
        var rewards = new List<ItemGrant>();
        if (ids.Count > (int)EnmSizeLimit.MaxAchievementLen || groups.Count > (int)EnmSizeLimit.MaxAchievementGroupLen
            || ids.Count + groups.Count == 0)
        {
            return new AchievementClaim(ClaimResponse((int)EnmTextCode.EnmTextWrongParam, [], []), []);
        }
        foreach (var id in ids.Distinct())
        {
            var code = ClaimCode(id, group: false);
            if (code != 0)
            {
                result = code;
                continue;
            }
            claimedIds.Add(id);
            rewards.AddRange(assets.Reward(id));
        }
        foreach (var id in groups.Distinct())
        {
            var code = ClaimCode(id, group: true);
            if (code != 0)
            {
                result = code;
                continue;
            }
            claimedGroups.Add(id);
            rewards.AddRange(assets.GroupReward(id));
        }
        if (claimedIds.Count + claimedGroups.Count > 0) result = 0;
        return new AchievementClaim(ClaimResponse(result, claimedIds, claimedGroups), rewards);
    }

    private static SCAchievementClaimReward ClaimResponse(int result, IEnumerable<uint> ids, IEnumerable<uint> groups) => new() {
        Result = result, AllAchievementIds = { ids }, AllAchievementGroupIds = { groups }
    };

    private int ClaimCode(uint id, bool group)
    {
        if (group ? !assets.HasGroup(id) : assets.Get(id) is null)
            return (int)EnmTextCode.EnmTextAchievementNotFound;
        if ((group ? assets.GroupReward(id) : assets.Reward(id)).Count == 0)
            return (int)EnmTextCode.EnmTextAchievementRewardNotFound;
        var finishTime = group ? _groups.GetValueOrDefault(id)?.FinishTime : _achievements.GetValueOrDefault(id)?.FinishTime;
        var rewarded = group ? _groups.GetValueOrDefault(id)?.IsRewarded : _achievements.GetValueOrDefault(id)?.IsRewarded;
        if (rewarded == true) return (int)EnmTextCode.EnmTextAchievementAlreadyReward;
        return finishTime is > 0 ? 0 : (int)EnmTextCode.EnmTextAchievementNotFinished;
    }

    public void MarkClaimed(SCAchievementClaimReward response)
    {
        foreach (var id in response.AllAchievementIds)
            _achievements[id] = _achievements[id] with { IsRewarded = true };
        foreach (var id in response.AllAchievementGroupIds)
            _groups[id] = _groups[id] with { IsRewarded = true };
    }
}
