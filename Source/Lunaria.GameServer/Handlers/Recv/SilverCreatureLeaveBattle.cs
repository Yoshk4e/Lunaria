using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleSilverCreatureLeaveBattle
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqSilverCreatureLeaveBattle)]
    public Task<SCResSilverCreatureLeaveBattleResult> OnPacket(NetContext ctx, CSReqSilverCreatureLeaveBattle req)
    {
        return Task.FromResult(ctx.Player.SilverCreatures.LeaveBattle());
    }
}
