using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleTmpTeamUpdateGem
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTmpTeamUpdateGemReq)]
    public async Task<SCTmpTeamUpdateGemRsp> OnPacket(NetContext ctx, CSTmpTeamUpdateGemReq req)
    {
        var reply = ctx.Player.UpdateTemporaryTeamGems(req.TeamType, req.TmpTeamData);
        await ctx.FlushGameplayChangesAsync().ConfigureAwait(false);
        return reply;
    }
}
