using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedSelections
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedChooseDropQueryReq)]
    public Task<SCWantedChooseDropQueryRsp> Query(NetContext ctx, CSWantedChooseDropQueryReq req) =>
        Task.FromResult(ctx.Player.Wanted.SelectedDrops(req.EntryId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedChooseDropSetReq)]
    public Task<SCWantedChooseDropSetRsp> Set(NetContext ctx, CSWantedChooseDropSetReq req) =>
        Task.FromResult(ctx.Player.Wanted.SelectDrops(req.EntryId, req.Indexes));
}
