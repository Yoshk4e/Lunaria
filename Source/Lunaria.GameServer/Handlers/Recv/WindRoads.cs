using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWindRoads
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqUnlockedWindRoads)]
    public Task<SCResUnlockedWindRoads> Data(NetContext ctx, CSReqUnlockedWindRoads req) => Task.FromResult(ctx.Player.UnlockedWindRoads());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqUnlockWindRoadByCost)]
    public Task<SCResUnlockWindRoadByCost> Unlock(NetContext ctx, CSReqUnlockWindRoadByCost req) =>
        Task.FromResult(ctx.Player.UnlockWindRoadByCost(req.WindRoadId));
}
