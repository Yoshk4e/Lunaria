using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Lunaria.GameServer.Services;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed partial class HandleFriends(SocialRepository social, SocialViews views, ProfileRepository profiles)
{
    private static long Role(NetContext ctx) => ctx.Player.Roles.Active()!.Id;
    private static bool ValidPeer(NetContext ctx, ulong peer) => peer is > 0 and <= long.MaxValue && peer != (ulong)Role(ctx);

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendListReq)]
    public async Task<SCFriendListRsp> List(NetContext ctx, CSFriendListReq req) =>
        new() { FriendList = { await views.FriendsAsync(Role(ctx)) } };

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendReceivedApplyListReq)]
    public async Task<SCFriendReceivedApplyListRsp> Received(NetContext ctx, CSFriendReceivedApplyListReq req) => new() {
        ReceivedApplyList = { await views.ApplicationsAsync(Role(ctx), true) }
    };

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendSentApplyListReq)]
    public async Task<SCFriendSentApplyListRsp> Sent(NetContext ctx, CSFriendSentApplyListReq req) => new() {
        SentApplyList = { await views.ApplicationsAsync(Role(ctx), false) }
    };

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendBlacklistReq)]
    public async Task<SCFriendBlacklistRsp> Blacklist(NetContext ctx, CSFriendBlacklistReq req) =>
        new() { Blacklist = { await views.BlacklistAsync(Role(ctx)) } };

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendRelationQueryReq)]
    public async Task<SCFriendRelationQueryRsp> Relations(NetContext ctx, CSFriendRelationQueryReq req)
    {
        if (req.UidList.Count > (int)EnmSizeLimit.MaxFriendRelationQueryBatch)
            return new() { Result = (int)EnmTextCode.EnmTextFriendBatchTooMany };

        var rows = await social.ReadAsync(Role(ctx));
        var reply = new SCFriendRelationQueryRsp();

        foreach (var uid in req.UidList.Where(uid => uid != 0).Distinct())
        {
            var own = rows.Where(row => row.RoleId == Role(ctx) && (ulong)row.PeerId == uid).OrderByDescending(row => row.Kind)
                .FirstOrDefault();

            var received = rows.FirstOrDefault(row =>
                row.PeerId == Role(ctx) && (ulong)row.RoleId == uid && row.Kind == SocialRelationKind.Application);

            var relation = uid == (ulong)Role(ctx) ? EnmFriendRelationFlag.FriendRelationSelf
                : own?.Kind == SocialRelationKind.Block ? EnmFriendRelationFlag.FriendRelationInBlacklist
                : own?.Kind == SocialRelationKind.Friend ? EnmFriendRelationFlag.FriendRelationFriend
                : received is not null ? EnmFriendRelationFlag.FriendRelationReceivedApply
                : own?.Kind == SocialRelationKind.Application ? EnmFriendRelationFlag.FriendRelationSentApply
                : EnmFriendRelationFlag.FriendRelationNone;

            reply.RelationList.Add(new FriendRelationData {
                Uid = uid, RelationFlags = (int)relation,
                RemarkName = relation == EnmFriendRelationFlag.FriendRelationFriend ?
                    Google.Protobuf.ByteString.CopyFrom(own!.Remark) :
                    Google.Protobuf.ByteString.Empty,
                RelationTime = checked((ulong)(relation == EnmFriendRelationFlag.FriendRelationReceivedApply ?
                    received!.Since :
                    own?.Since ?? 0))
            });
        }
        return reply;
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendApplyReq)]
    public async Task<SCFriendApplyRsp> Apply(NetContext ctx, CSFriendApplyReq req)
    {
        var code = await ApplicationCodeAsync(ctx, req.Uid);
        if (code == 0) code = await social.ApplyAsync(Role(ctx), (long)req.Uid, ctx.Player.UtcNow);
        var reply = new SCFriendApplyRsp { Result = code, Uid = req.Uid };

        if (code == 0)
        {
            reply.SentApplyData = (await views.ApplicationsAsync(Role(ctx), false)).FirstOrDefault(row => row.ProfileData.Uid == req.Uid);
            await views.NotifyAsync(Role(ctx));
            await views.NotifyAsync((long)req.Uid);
        }
        return reply;
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendHandleApplyReq)]
    public async Task<SCFriendHandleApplyRsp> Handle(NetContext ctx, CSFriendHandleApplyReq req)
    {
        var reply = new SCFriendHandleApplyRsp { Accept = req.Accept };

        if (req.UidList.Count > (int)EnmSizeLimit.MaxFriendHandleApplyBatch)
            return new() { Result = (int)EnmTextCode.EnmTextFriendBatchTooMany, Accept = req.Accept };

        foreach (var uid in req.UidList.Distinct())
        {
            if (!ValidPeer(ctx, uid) || req.Accept && await ApplicationCodeAsync(ctx, uid, checkAllowsApplications: false) != 0) continue;
            if (!await social.HandleAsync(Role(ctx), (long)uid, req.Accept, ctx.Player.UtcNow)) continue;

            reply.UidList.Add(uid);
            await views.NotifyAsync((long)uid);
        }

        if (req.Accept)
            reply.AddedFriendList.AddRange((await views.FriendsAsync(Role(ctx))).Where(row => reply.UidList.Contains(row.ProfileData.Uid)));
        await views.NotifyAsync(Role(ctx));
        return reply;
    }

    private async Task<int> ApplicationCodeAsync(NetContext ctx, ulong uid, bool checkAllowsApplications = true)
    {
        if (uid == (ulong)Role(ctx)) return (int)EnmTextCode.EnmTextFriendTargetIsSelf;
        if (!ValidPeer(ctx, uid)) return (int)EnmTextCode.EnmTextSnsRoleNotExist;
        if (ctx.Assets.FunctionDisable.IsDisabled(SystemFunction.AddFriend)) return (int)EnmTextCode.EnmTextSystemDisabledByAdmin;

        if (ctx.Player.Profiles.Setting(EnmFriendSettingType.FriendSettingSdkSocialRestricted) != 0)
            return (int)EnmTextCode.EnmTextSdkSocialRestricted;

        if (ctx.Player.Profiles.Setting(EnmFriendSettingType.FriendSettingPsCommunicationRestricted) != 0)
            return (int)EnmTextCode.EnmTextFriendPsCommunicationRestricted;

        var peer = await profiles.ReadAsync(uid);
        if (peer is null) return (int)EnmTextCode.EnmTextSnsRoleNotExist;

        if (peer.Profiles.Setting(EnmFriendSettingType.FriendSettingSdkSocialRestricted) != 0)
            return (int)EnmTextCode.EnmTextSdkSocialPeerRestricted;

        if (checkAllowsApplications && peer.Profiles.Setting(EnmFriendSettingType.FriendSettingAllowBeApplied) == 0)
            return (int)EnmTextCode.EnmTextFriendPeerRefuseApplied;

        return peer.Profiles.State.Platform.Platform != ctx.Player.Profiles.State.Platform.Platform
               && (peer.Profiles.Setting(EnmFriendSettingType.FriendSettingPsCrossPlayRestricted) != 0
                   || ctx.Player.Profiles.Setting(EnmFriendSettingType.FriendSettingPsCrossPlayRestricted) != 0) ?
            (int)EnmTextCode.EnmTextFriendPsCrossPlayRestricted :
            0;
    }
}
