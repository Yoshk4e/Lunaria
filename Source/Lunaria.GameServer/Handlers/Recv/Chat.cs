using Lunaria.Game.Player.Persistence;
using Lunaria.GameServer.Net;
using Lunaria.GameServer.Services;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleChat(ChatRepository chats, ChatService service)
{
    private static bool ValidPeer(NetContext ctx, ulong peer) =>
        peer is > 0 and <= long.MaxValue && peer != (ulong)ctx.Player.Roles.Active()!.Id;

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChatGetConvList)]
    public async Task<SCChatGetConvList> List(NetContext ctx, CSChatGetConvList req) => new() {
        Convs = { await chats.ListAsync(ctx.Player.Roles.Active()!.Id) }
    };

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChatCreateConv)]
    public async Task<SCChatCreateConv> Create(NetContext ctx, CSChatCreateConv req)
    {
        var check = await service.CheckAsync(ctx, req.PeerRoleId);

        return check.Code == 0 ?
            new() { Conv = await chats.CreateAsync(ctx.Player.Roles.Active()!.Id, (long)req.PeerRoleId) } :
            new() { Result = check.Code };
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChatDelConv)]
    public Task<SCChatDelConv> Delete(NetContext ctx, CSChatDelConv req) => ValidPeer(ctx, req.PeerRoleId) ?
        chats.DeleteAsync(ctx.Player.Roles.Active()!.Id, (long)req.PeerRoleId) :
        Task.FromResult(new SCChatDelConv { Result = (int)EnmTextCode.EnmTextChatTargetInvalid, PeerRoleId = req.PeerRoleId });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChatGetMsgList)]
    public Task<SCChatGetMsgList> History(NetContext ctx, CSChatGetMsgList req) => ValidPeer(ctx, req.PeerRoleId) ?
        chats.HistoryAsync(ctx.Player.Roles.Active()!.Id, (long)req.PeerRoleId, req.FromSeq, req.Count) :
        Task.FromResult(new SCChatGetMsgList { Result = (int)EnmTextCode.EnmTextChatTargetInvalid, PeerRoleId = req.PeerRoleId });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChatSendMsg)]
    public Task<SCChatSendMsg> Send(NetContext ctx, CSChatSendMsg req) => service.SendAsync(ctx, req);

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChatClearUnread)]
    public Task<SCChatClearUnread> Read(NetContext ctx, CSChatClearUnread req) => ValidPeer(ctx, req.PeerRoleId) ?
        chats.ReadAsync(ctx.Player.Roles.Active()!.Id, (long)req.PeerRoleId) :
        Task.FromResult(new SCChatClearUnread { Result = (int)EnmTextCode.EnmTextChatTargetInvalid, PeerRoleId = req.PeerRoleId });
}
