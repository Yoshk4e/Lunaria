using Msg;
using Lunaria.GameServer.Net;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed partial class HandleFriends
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendRemoveReq)]
    public async Task<SCFriendRemoveRsp> Remove(NetContext ctx, CSFriendRemoveReq req)
    {
        var code = ValidPeer(ctx, req.Uid) ? await social.RemoveAsync(Role(ctx), (long)req.Uid) : (int)EnmTextCode.EnmTextFriendNotFriend;

        if (code == 0)
        {
            await views.NotifyAsync(Role(ctx));
            await views.NotifyAsync((long)req.Uid);
        }
        return new() { Result = code, Uid = req.Uid };
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendAddToBlacklistReq)]
    public async Task<SCFriendAddToBlacklistRsp> Block(NetContext ctx, CSFriendAddToBlacklistReq req)
    {
        if (!ValidPeer(ctx, req.Uid) || await profiles.ReadAsync(req.Uid) is null)
            return new() { Result = (int)EnmTextCode.EnmTextSnsRoleNotExist, Uid = req.Uid };

        var (code, wasFriend) = await social.BlockAsync(Role(ctx), (long)req.Uid, ctx.Player.UtcNow);
        var reply = new SCFriendAddToBlacklistRsp { Result = code, Uid = req.Uid, WasFriend = wasFriend };

        if (code == 0)
        {
            reply.BlacklistData = (await views.BlacklistAsync(Role(ctx))).Single(row => row.ProfileData.Uid == req.Uid);
            await views.NotifyAsync(Role(ctx));
            await views.NotifyAsync((long)req.Uid);
        }
        return reply;
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendRemoveFromBlacklistReq)]
    public async Task<SCFriendRemoveFromBlacklistRsp> Unblock(NetContext ctx, CSFriendRemoveFromBlacklistReq req)
    {
        var code = ValidPeer(ctx, req.Uid) ?
            await social.UnblockAsync(Role(ctx), (long)req.Uid) :
            (int)EnmTextCode.EnmTextFriendNotInBlacklist;
        if (code == 0) await views.NotifyAsync(Role(ctx));
        return new() { Result = code, Uid = req.Uid };
    }
}
