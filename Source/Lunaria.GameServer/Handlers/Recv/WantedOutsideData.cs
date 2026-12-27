using Lunaria.Game.Resources.Tables;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedOutsideData
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedOutsideData)]
    public Task<SCWantedOutsideData> OnPacket(NetContext ctx, CSWantedOutsideData req)
    {
        return Task.FromResult(ctx.Player.Wanted.ToOutsideData(req.GroupId));
    }

    [RequireLogin(Reply = typeof(SCWantedWPSwitchQueryRsp))]
    [GameHandler(EClientServerCmds.CsWantedWpSwitchQueryReq)]
    public Task<SCWantedWPSwitchQueryRsp> QuerySwitches(NetContext ctx, CSWantedWPSwitchQueryReq req) =>
        Task.FromResult(ctx.Player.Wanted.QuerySwitches());

    [RequireLogin(Reply = typeof(SCWantedWPSwitchSetRsp))]
    [GameHandler(EClientServerCmds.CsWantedWpSwitchSetReq)]
    public Task<SCWantedWPSwitchSetRsp> SetSwitch(NetContext ctx, CSWantedWPSwitchSetReq req) =>
        Task.FromResult(ctx.Player.Wanted.SetSwitch(req.Id, (WantedSwitchValue)req.Value));
}
