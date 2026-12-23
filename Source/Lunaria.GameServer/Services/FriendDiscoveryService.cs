using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Player.Text;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Services;

public sealed partial class FriendDiscoveryService(FriendDiscoveryRepository candidates, SocialRepository social, SocialViews views)
{
    public async Task<SCFriendSearchRsp> SearchAsync(NetContext ctx, CSFriendSearchReq request)
    {
        var code = AccessCode(ctx, SystemFunction.FriendSearchUI);
        if (code != 0) return new() { Result = code };

        var input = FriendTextValidator.Search(request.Keyword.Span, ctx.Assets);
        if (input.Code != 0) return new() { Result = input.Code };

        var query = FriendSearchQuery.Parse(input.Text);
        var position = ctx.Player.FriendDiscovery.Position(input.Text, request.Cursor);

        if (query.Kind == FriendSearchKind.Invalid || position.Code != 0 ||
            query.Kind != FriendSearchKind.Prefix && request.Cursor.Length != 0)
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        if (!ctx.Player.FriendDiscovery.BeginSearch(ctx.Player.UtcNow))
            return new() { Result = (int)EnmTextCode.EnmTextFriendReqTooFrequent, HasMore = true, NextCursor = request.Cursor };

        var page = await candidates.SearchAsync(query, position.Offset);

        if (query.Kind != FriendSearchKind.Prefix && page.Candidates.Count == 0)
            return new() { Result = (int)EnmTextCode.EnmTextSnsRoleNotExist };

        var role = ctx.Player.Roles.Active()!.Id;
        var relations = await social.ReadAsync(role);
        var response = new SCFriendSearchRsp { HasMore = page.HasMore };

        foreach (var candidate in page.Candidates)
        {
            code = candidate.RoleId == role ?
                (int)EnmTextCode.EnmTextFriendTargetIsSelf :
                relations.Any(row => row.RoleId == role && row.PeerId == candidate.RoleId && row.Kind == SocialRelationKind.Friend) ?
                    (int)EnmTextCode.EnmTextFriendAlreadyFriend :
                    PeerCode(ctx, candidate);

            if (code != 0)
            {
                if (query.Kind != FriendSearchKind.Prefix) return new() { Result = code };

                continue;
            }
            response.SearchResultList.Add(await ResultAsync(ctx, candidate, relations));
        }
        response.NextCursor = ctx.Player.FriendDiscovery.FinishSearch(input.Text, page.NextOffset, page.HasMore);
        return response;
    }

    private async Task<FriendSearchResultData> ResultAsync(
        NetContext ctx,
        FriendDiscoveryCandidate candidate,
        IReadOnlyList<SocialRelation> relations
    )
    {
        var role = ctx.Player.Roles.Active()!.Id;

        return new() {
            ProfileData = await views.ProfileAsync(candidate.RoleId),
            HasSentFriendApply = relations.Any(row =>
                row.RoleId == role && row.PeerId == candidate.RoleId && row.Kind == SocialRelationKind.Application),
            InMyBlacklist = relations.Any(row => row.RoleId == role && row.PeerId == candidate.RoleId && row.Kind == SocialRelationKind.Block),
            IsOnline = ctx.Runtime.Sessions.ForRole(candidate.RoleId) is not null,
            LastOnlineTime =
                checked((ulong)new DateTimeOffset(DateTime.SpecifyKind(candidate.LastActive, DateTimeKind.Utc)).ToUnixTimeSeconds())
        };
    }

    private static int AccessCode(NetContext ctx, SystemFunction system) => ctx.Assets.FunctionDisable.IsDisabled(system)
                                                                            || ctx.Assets.FunctionDisable.IsDisabled(SystemFunction.FriendUI) ?
        (int)EnmTextCode.EnmTextSystemDisabledByAdmin :
        ctx.Player.Profiles.Setting(EnmFriendSettingType.FriendSettingSdkSocialRestricted) != 0 ?
            (int)EnmTextCode.EnmTextSdkSocialRestricted :
            0;

    private static int PeerCode(NetContext ctx, FriendDiscoveryCandidate candidate)
    {
        if (!candidate.Profile.Initialized) return (int)EnmTextCode.EnmTextSnsRoleNotExist;

        if (candidate.Setting(EnmFriendSettingType.FriendSettingSdkSocialRestricted) != 0)
            return (int)EnmTextCode.EnmTextSdkSocialPeerRestricted;

        return candidate.Profile.Platform.Platform != ctx.Player.Profiles.State.Platform.Platform
               && (candidate.Setting(EnmFriendSettingType.FriendSettingPsCrossPlayRestricted) != 0
                   || ctx.Player.Profiles.Setting(EnmFriendSettingType.FriendSettingPsCrossPlayRestricted) != 0) ?
            (int)EnmTextCode.EnmTextFriendPsCrossPlayRestricted :
            0;
    }
}
