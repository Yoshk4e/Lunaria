using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleGameTimeAlign
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsGametimeAlignReq)]
    public Task<SCGameTimeAlignRsp> OnPacket(NetContext ctx, CSGameTimeAlignReq req) => Task.FromResult(new SCGameTimeAlignRsp {
        CurTime = ctx.Player.GameTimeMinutes,
        CurWeather = (uint)ctx.Player.CurrentWeather
    });
}
