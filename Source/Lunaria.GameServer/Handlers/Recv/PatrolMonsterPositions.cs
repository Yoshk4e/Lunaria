using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandlePatrolMonsterPositions
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsPatrolMonsterPosReq)]
    public Task<SCPatrolMonsterPosRes> OnPacket(NetContext ctx, CSPatrolMonsterPosReq req)
    {
        // The 1.0 export omits cluster positions and rotations. Return no overrides until they are available.
        return Task.FromResult(new SCPatrolMonsterPosRes { Result = 0 });
    }
}
