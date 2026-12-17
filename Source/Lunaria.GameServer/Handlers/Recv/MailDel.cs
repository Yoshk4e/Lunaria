using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;


public sealed class HandleMailDel(ILogger<HandleMailDel> logger)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMailDel)]
    public Task<SCMailDel> OnPacket(NetContext ctx, CSMailDel req)
    {
        var code = ctx.Player.DeleteMail(req.MailId);
        if (code != 0)
            return Task.FromResult(new SCMailDel {
                Result = code,
                MailId = req.MailId
            });

        logger.LogDebug("mail {MailId} deleted", req.MailId);

        return Task.FromResult(new SCMailDel {
            Result = 0,
            MailId = req.MailId
        });
    }
}
