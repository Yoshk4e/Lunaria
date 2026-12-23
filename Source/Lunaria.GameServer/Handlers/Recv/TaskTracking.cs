using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleTaskTracking
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskTrackDataReq)]
    public Task<SCTaskTrackDataRsp> Query(NetContext ctx, CSTaskTrackDataReq req) => Task.FromResult(ctx.Player.Tasks.TrackingData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskTrackReq)]
    public Task<SCTaskTrackRsp> Track(NetContext ctx, CSTaskTrackReq req) => Task.FromResult(new SCTaskTrackRsp {
        Result = ctx.Player.Tasks.TrackTask(req.WorldMapId, req.Task),
        Task = req.Task?.Clone(),
        WorldMapId = req.WorldMapId
    });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskCancelTrackReq)]
    public Task<SCTaskCancelTrackRsp> Cancel(NetContext ctx, CSTaskCancelTrackReq req) => Task.FromResult(new SCTaskCancelTrackRsp {
        Result = ctx.Player.Tasks.CancelTrackedTask(req.WorldMapId, req.Task),
        Task = req.Task?.Clone(),
        WorldMapId = req.WorldMapId
    });
}
