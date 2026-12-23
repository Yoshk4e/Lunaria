using Google.Protobuf;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Text;
using Lunaria.GameServer.Net;
using Lunaria.GameServer.Services;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleFriendDiscovery(FriendDiscoveryService discovery, SocialRepository social, SocialViews views)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendSearchReq)]
    public Task<SCFriendSearchRsp> Search(NetContext ctx, CSFriendSearchReq req) => discovery.SearchAsync(ctx, req);

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendRecommendListReq)]
    public Task<SCFriendRecommendListRsp> Recommend(NetContext ctx, CSFriendRecommendListReq req) => discovery.RecommendAsync(ctx);

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFriendUpdateRemarkNameReq)]
    public async Task<SCFriendUpdateRemarkNameRsp> Remark(NetContext ctx, CSFriendUpdateRemarkNameReq req)
    {
        var role = ctx.Player.Roles.Active()!.Id;

        if (req.Uid is 0 or > long.MaxValue || req.Uid == (ulong)role)
            return new() { Result = (int)EnmTextCode.EnmTextFriendNotFriend, Uid = req.Uid };

        var input = FriendTextValidator.Remark(req.RemarkName.Span, ctx.Assets);
        var bytes = ByteString.CopyFromUtf8(input.Text);
        var code = input.Code != 0 ? input.Code : await social.SetRemarkAsync(role, (long)req.Uid, bytes.ToByteArray());
        if (code == 0) await ctx.NotifyAsync(new SCFriendListChangedNtf { FriendList = { await views.FriendsAsync(role) } });
        return new() { Result = code, Uid = req.Uid, RemarkName = code == 0 ? bytes : ByteString.Empty };
    }
}
