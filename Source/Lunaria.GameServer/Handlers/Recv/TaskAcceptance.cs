using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleTaskAcceptance
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskAcceptInfoReq)]
    public Task<SCTaskAcceptInfoRsp> Query(NetContext ctx, CSTaskAcceptInfoReq req) => Task.FromResult(ctx.Player.TaskAcceptanceData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskAcceptCondUpdateReq)]
    public Task<SCTaskAcceptCondUpdateRsp> Report(NetContext ctx, CSTaskAcceptCondUpdateReq req) =>
        Task.FromResult(ctx.Player.ReportTaskAcceptanceCondition(req.CondId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskAcceptReq)]
    public Task<SCTaskAcceptRsp> Accept(NetContext ctx, CSTaskAcceptReq req) =>
        Task.FromResult(ctx.Player.AcceptTask(req.TaskType, req.TaskId));
}
