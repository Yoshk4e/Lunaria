using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleLetters
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsLetterAllReq)]
    public Task<SCLetterAllRsp> All(NetContext ctx, CSLetterAllReq req) => Task.FromResult(ctx.Player.LetterData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsLetterReadReq)]
    public Task<SCLetterReadRsp> Read(NetContext ctx, CSLetterReadReq req) => Task.FromResult(ctx.Player.ReadLetter(req.LetterId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsLetterReplyReq)]
    public Task<SCLetterReplyRsp> Reply(NetContext ctx, CSLetterReplyReq req) => Task.FromResult(
        ctx.Player.ReplyLetter(req.LetterId, req.OptionId, req.CommitItems.Select(item => new ItemGrant(item.ItemId, item.Count)).ToArray()));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsLetterGetRewardReq)]
    public Task<SCLetterGetRewardRsp> Reward(NetContext ctx, CSLetterGetRewardReq req) =>
        Task.FromResult(ctx.Player.ClaimLetterReward(req.LetterId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsLetterMarkPageOpenedReq)]
    public Task<SCLetterMarkPageOpenedRsp> Open(NetContext ctx, CSLetterMarkPageOpenedReq req) => Task.FromResult(ctx.Player.OpenLetterPage());
}
