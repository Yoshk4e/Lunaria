using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleBalatro
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroQueryReq)]
    public Task<SCBalatroQueryRsp> Query(NetContext ctx, CSBalatroQueryReq req) => Task.FromResult(ctx.Player.BalatroData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroStartReq)]
    public Task<SCBalatroStartRsp> Start(NetContext ctx, CSBalatroStartReq req) => Task.FromResult(ctx.Player.StartBalatro(req.LevelId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroBlindStartReq)]
    public Task<SCBalatroBlindStartRsp> StartBlind(NetContext ctx, CSBalatroBlindStartReq req) =>
        Task.FromResult(ctx.Player.StartBalatroBlind(req.ClientSnapshot));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroBlindEndReq)]
    public Task<SCBalatroBlindEndRsp> EndBlind(NetContext ctx, CSBalatroBlindEndReq req) =>
        Task.FromResult(ctx.Player.FinishBalatroBlind(req));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroShopBuyReq)]
    public Task<SCBalatroShopBuyRsp> Buy(NetContext ctx, CSBalatroShopBuyReq req) => Task.FromResult(ctx.Player.BuyBalatroItem(req.ItemIndex));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroShopRefreshReq)]
    public Task<SCBalatroShopRefreshRsp> Refresh(NetContext ctx, CSBalatroShopRefreshReq req) =>
        Task.FromResult(ctx.Player.RefreshBalatroShop());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroShopSyncInventoryReq)]
    public Task<SCBalatroShopSyncInventoryRsp> Inventory(NetContext ctx, CSBalatroShopSyncInventoryReq req) =>
        Task.FromResult(ctx.Player.SyncBalatroInventory(req.Inventory));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroUseItemReq)]
    public Task<SCBalatroUseItemRsp> Use(NetContext ctx, CSBalatroUseItemReq req) =>
        Task.FromResult(ctx.Player.UseBalatroItem(req.ItemType, req.ItemId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroSellItemReq)]
    public Task<SCBalatroSellItemRsp> Sell(NetContext ctx, CSBalatroSellItemReq req) =>
        Task.FromResult(ctx.Player.SellBalatroItem(req.ItemType, req.ItemId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroSyncSnapshotReq)]
    public Task<SCBalatroSyncSnapshotRsp> Snapshot(NetContext ctx, CSBalatroSyncSnapshotReq req) =>
        Task.FromResult(ctx.Player.SyncBalatroSnapshot(req.ClientSnapshot));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroQuitReq)]
    public Task<SCBalatroQuitRsp> Quit(NetContext ctx, CSBalatroQuitReq req) => Task.FromResult(ctx.Player.QuitBalatro());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroHellContinueReq)]
    public Task<SCBalatroHellContinueRsp> ContinueHell(NetContext ctx, CSBalatroHellContinueReq req) =>
        Task.FromResult(ctx.Player.ContinueBalatroHell());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBalatroEndReq)]
    public Task<SCBalatroEndRsp> Settle(NetContext ctx, CSBalatroEndReq req) => Task.FromResult(ctx.Player.SettleBalatro(req));
}
