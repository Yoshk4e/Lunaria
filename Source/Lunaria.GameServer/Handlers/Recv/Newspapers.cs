using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleNewspapers
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNewspaperAllReq)]
    public Task<SCNewspaperAllRsp> Data(NetContext ctx, CSNewspaperAllReq req) => Task.FromResult(ctx.Player.NewspaperData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsNewspaperPublishReq)]
    public Task<SCNewspaperPublishRsp> Publish(NetContext ctx, CSNewspaperPublishReq req) => Task.FromResult(ctx.Player.PublishNewspaper(req));
}
