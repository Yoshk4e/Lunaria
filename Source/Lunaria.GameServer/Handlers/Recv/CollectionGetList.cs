using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCollectionGetList(ILogger<HandleCollectionGetList> logger)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCollectionGetList)]
    public Task<SCCollectionGetList> OnPacket(NetContext ctx, CSCollectionGetList req)
    {
        var now = ctx.Player.UtcNow;
        var items = ctx.Player.GetCollections(req.BlockList, req.SkipDynamic, now);

        var res = new SCCollectionGetList { Result = 0 };
        res.ItemList.AddRange(items);

        logger.LogDebug("collection list: blocks {Blocks}, static only {StaticOnly}, {Count} nodes", req.BlockList, req.SkipDynamic,
            items.Count);
        return Task.FromResult(res);
    }
}
