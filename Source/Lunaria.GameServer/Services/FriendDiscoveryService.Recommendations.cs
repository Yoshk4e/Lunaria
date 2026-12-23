using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Services;

public sealed partial class FriendDiscoveryService
{
    public async Task<SCFriendRecommendListRsp> RecommendAsync(NetContext ctx)
    {
        var response = new SCFriendRecommendListRsp {
            AllowRecommend = ctx.Player.Profiles.Setting(EnmFriendSettingType.FriendSettingAllowRecommend) != 0
        };
        var code = AccessCode(ctx, SystemFunction.FriendRecommendSystem);

        if (code == 0 && ctx.Player.Profiles.Setting(EnmFriendSettingType.FriendSettingRecvSysRecommend) == 0)
            code = (int)EnmTextCode.EnmTextFriendRecvSysRecommendOff;

        if (code == 0 && !ctx.Player.FriendDiscovery.BeginRecommendations(ctx.Player.UtcNow))
            code = (int)EnmTextCode.EnmTextFriendReqTooFrequent;

        if (code != 0)
        {
            response.Result = code;
            return response;
        }
        var role = ctx.Player.Roles.Active()!.Id;
        var relations = await social.ReadAsync(role);

        var excluded = relations.Select(row => row.RoleId == role ? row.PeerId : row.RoleId).Append(role)
            .Concat(ctx.Player.FriendDiscovery.RecentlyShown(ctx.Player.UtcNow).Select(id => (long)id)).ToHashSet();

        foreach (var candidate in await candidates.RecommendationsAsync(excluded))
        {
            if (PeerCode(ctx, candidate) != 0 || candidate.Setting(EnmFriendSettingType.FriendSettingAllowRecommend) == 0) continue;

            response.RecommendFriendList.Add(await ResultAsync(ctx, candidate, relations));
            if (response.RecommendFriendList.Count == ctx.Assets.Friends.RecommendationCount) break;
        }
        ctx.Player.FriendDiscovery.RecordRecommendations(response.RecommendFriendList.Select(row => row.ProfileData.Uid), ctx.Player.UtcNow);
        return response;
    }
}
