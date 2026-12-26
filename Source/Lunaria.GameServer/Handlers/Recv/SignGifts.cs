using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleSignGifts
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsSignGiftListReq)]
    public Task<SCSignGiftListRsp> List(NetContext ctx, CSSignGiftListReq req) => Task.FromResult(ctx.Player.SignGiftData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsSignGiftClaimReq)]
    public Task<SCSignGiftClaimRsp> Claim(NetContext ctx, CSSignGiftClaimReq req) => Task.FromResult(ctx.Player.ClaimSignGift(req.GiftId));
}
