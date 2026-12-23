using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleNpcPositions
{
    // Request limits documented by cs_npc.proto.
    private const int MaxMapIds = 2000;
    private const int MaxNpcIds = 200;

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNpcPosReq)]
    public Task<SCNpcPosRes> ByMap(NetContext ctx, CSNpcPosReq req)
    {
        if (req.MapIds.Count > MaxMapIds)
            return Task.FromResult(new SCNpcPosRes { Result = (int)EnmTextCode.EnmTextWrongParam });

        var reply = new SCNpcPosRes();
        reply.Npcs.AddRange(ctx.Assets.Maps.NpcPositions(req.MapIds));
        return Task.FromResult(reply);
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNpcPosByIdReq)]
    public Task<SCNpcPosByIdRes> ById(NetContext ctx, CSNpcPosByIdReq req)
    {
        if (req.NpcIds.Count > MaxNpcIds)
            return Task.FromResult(new SCNpcPosByIdRes { Result = (int)EnmTextCode.EnmTextWrongParam });

        var reply = new SCNpcPosByIdRes();
        reply.Npcs.AddRange(ctx.Assets.Maps.NpcPositionsById(req.NpcIds));
        return Task.FromResult(reply);
    }
}
