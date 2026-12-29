using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleTaskGet
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTaskGetReq)]
    public Task<SCTaskGetRsp> OnPacket(NetContext ctx, CSTaskGetReq req)
    {
        var reply = new SCTaskGetRsp();

        foreach (var task in req.Task)
        {
            var data = ctx.Player.Tasks.TaskDataOf(task.TaskType, task.TaskId)
                ?? ctx.Player.Tasks.NotStartedTaskDataOf(task.TaskType, task.TaskId);

            var result = data is not null ? 0 :
                ctx.Assets.Tasks.TaskExists(task.TaskType, task.TaskId) ? (int)EnmTextCode.EnmTextTaskNotActivated :
                (int)EnmTextCode.EnmTextTaskIdNotFound;

            reply.Tasks.Add(new TaskOneData {
                Result = result,
                Task = data,
                Finished = ctx.Player.Tasks.IsFinished(task.TaskType, task.TaskId)
            });
        }
        return Task.FromResult(reply);
    }
}
