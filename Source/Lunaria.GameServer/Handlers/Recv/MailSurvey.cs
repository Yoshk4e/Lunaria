using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleMailSurvey
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqWjCompletionQuery)]
    public Task<SCWjCompletionQueryRsp> OnPacket(NetContext ctx, CSWjCompletionQueryReq req) =>
        Task.FromResult(ctx.Player.MailSurveyData(req.SurveyIds.ToArray()));
}
