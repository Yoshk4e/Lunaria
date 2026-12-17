using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCaseCluePut
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCaseCluePut)]
    public Task<SCCaseCluePut> OnPacket(NetContext ctx, CSCaseCluePut req)
    {
        return Task.FromResult(ctx.Player.PutCaseClues(req.Clues));
    }
}
