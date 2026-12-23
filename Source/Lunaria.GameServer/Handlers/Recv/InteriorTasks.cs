using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleInteriorTasks
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseInteriorTaskInfoReq)]
    public Task<SCHouseInteriorTaskInfoRsp> Query(NetContext ctx, CSHouseInteriorTaskInfoReq req) =>
        Task.FromResult(ctx.Player.InteriorTaskData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseInteriorTaskClaimReq)]
    public Task<SCHouseInteriorTaskClaimRsp> ClaimTasks(NetContext ctx, CSHouseInteriorTaskClaimReq req) =>
        Task.FromResult(ctx.Player.ClaimInteriorTasks(req.TaskId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseInteriorChapterClaimReq)]
    public Task<SCHouseInteriorChapterClaimRsp> ClaimChapter(NetContext ctx, CSHouseInteriorChapterClaimReq req) =>
        Task.FromResult(ctx.Player.ClaimInteriorChapter(req.ChapterId, req.FinishTaskCount));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseInteriorCharInteractReq)]
    public Task<SCHouseInteriorCharInteractRsp> Interact(NetContext ctx, CSHouseInteriorCharInteractReq req) =>
        Task.FromResult(ctx.Player.InteractWithHouseCharacter(req.HouseId, req.CharId, req.FurnitureId));
}
