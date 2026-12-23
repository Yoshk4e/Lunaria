using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleTaskLifecycle
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskActivateReq)]
    public Task<SCTaskActivateRsp> Activate(NetContext ctx, CSTaskActivateReq request) =>
        Task.FromResult(ctx.Player.ActivateQuest(request.TaskType, request.TaskId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskResetReq)]
    public Task<SCTaskResetRsp> Reset(NetContext ctx, CSTaskResetReq request) =>
        Task.FromResult(ctx.Player.ResetQuests(request.Tasks));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskLocalVarUpdateReq)]
    public Task<SCTaskLocalVarUpdateRsp> Variable(NetContext ctx, CSTaskLocalVarUpdateReq request) =>
        Task.FromResult(ctx.Player.UpdateQuestVariable(request));
}
