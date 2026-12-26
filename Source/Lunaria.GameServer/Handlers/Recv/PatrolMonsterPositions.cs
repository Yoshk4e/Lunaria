using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandlePatrolMonsterPositions
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsPatrolMonsterPosReq)]
    public Task<SCPatrolMonsterPosRes> OnPacket(NetContext ctx, CSPatrolMonsterPosReq req)
    {
        var reply = new SCPatrolMonsterPosRes();
        reply.Monsters.AddRange(ctx.Assets.Patrols.Positions(req.BlockList));
        return Task.FromResult(reply);
    }
}
