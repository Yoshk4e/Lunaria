using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleItemUseCount
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsItemUseCount)]
    public Task<SCItemUseCount> OnPacket(NetContext ctx, CSItemUseCount req)
    {
        SCItemUseCount Reject(int code)
        {
            return new SCItemUseCount {
                Result = code,
                ItemId = req.ItemId,
                Success = 0,
                Total = req.ItemNum
            };
        }

        var outcome = ctx.Player.UseItem(req.ItemId, req.ItemNum, req.Params, req.ExpireTime);

        if (outcome.Code != 0)
            return Task.FromResult(Reject(outcome.Code));

        return Task.FromResult(new SCItemUseCount {
            Result = 0,
            ItemId = req.ItemId,
            Success = outcome.Used,
            Total = req.ItemNum
        });
    }
}
