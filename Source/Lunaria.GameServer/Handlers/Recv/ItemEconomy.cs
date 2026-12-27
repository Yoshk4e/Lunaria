using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleItemEconomy
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDecomposeItem)]
    public Task<SCDecomposeItem> Decompose(NetContext ctx, CSDecomposeItem req) => Task.FromResult(ctx.Player.DecomposeItems(req.Items));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMiniItemExchangeReq)]
    public Task<SCMiniItemExchangeRsp> Exchange(NetContext ctx, CSMiniItemExchangeReq req) => Task.FromResult(ctx.Player.ExchangeItem(req));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMiniMultiItemExchangeReq)]
    public Task<SCMiniMultiItemExchangeRsp> ExchangeMany(NetContext ctx, CSMiniMultiItemExchangeReq req) =>
        Task.FromResult(ctx.Player.ExchangeItems(req.Entries));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMiniDiamondPowerExchangeReq)]
    public Task<SCMiniDiamondPowerExchangeRsp> ExchangeStamina(NetContext ctx, CSMiniDiamondPowerExchangeReq req) =>
        Task.FromResult(ctx.Player.ExchangeStamina(req.ExchangeId));
}
