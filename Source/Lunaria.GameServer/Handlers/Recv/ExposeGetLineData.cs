using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleExposeGetLineData
{
    [RequireLogin(Reply = typeof(SCExposeGetLineData))]
    [GameHandler(EClientServerCmds.CsExposeGetLineData)]
    public Task<SCExposeGetLineData> OnPacket(NetContext ctx, CSExposeGetLineData req) =>
        Task.FromResult(ctx.Player.ExposeLines(req.LineIds));
}
