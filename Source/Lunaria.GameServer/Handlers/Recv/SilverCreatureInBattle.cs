using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleSilverCreatureInBattle
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqSilverCreatureInBattle)]
    public Task<SCResSilverCreatureInBattleResult> OnPacket(NetContext ctx, CSReqSilverCreatureInBattle req)
    {
        return Task.FromResult(ctx.Player.SilverCreatures.SetInBattle(req.UniqId));
    }
}
