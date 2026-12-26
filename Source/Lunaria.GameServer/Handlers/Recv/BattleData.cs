using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleBattleData
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsGetBattleDataReq)]
    public Task<SCGetBattleDataRsp> Get(NetContext ctx, CSGetBattleDataReq req) =>
        Task.FromResult(ctx.Player.BattleData.Get(req, ctx.Player.CurrentBattle?.DataKey));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsClearBattleDataReq)]
    public Task<SCClearBattleDataRsp> Clear(NetContext ctx, CSClearBattleDataReq req) =>
        Task.FromResult(ctx.Player.BattleData.Clear(req, ctx.Player.CurrentBattle?.DataKey));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsAllBattleDataReq)]
    public Task<SCAllBattleDataRsp> All(NetContext ctx, CSAllBattleDataReq req) => Task.FromResult(ctx.Player.BattleData.All());
}
