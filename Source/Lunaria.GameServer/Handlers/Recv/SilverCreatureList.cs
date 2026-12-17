using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleSilverCreatureList
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsSilverCreatureReq)]
    public Task<SCSilverCreatureRsp> OnPacket(NetContext ctx, CSSilverCreatureReq req)
    {
        return Task.FromResult(ctx.Player.SilverCreatureData());
    }
}
