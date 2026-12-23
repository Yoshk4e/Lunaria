using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDungeonsEnter
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDungeonsEnter)]
    public Task<SCDungeonsEnter> OnPacket(NetContext ctx, CSDungeonsEnter req)
    {
        var outcome = ctx.Player.EnterDungeon(req.DungeonsId, req.RewardSelectDropId, req.ContinuousTimes);

        if (outcome.Code != 0)
            return Task.FromResult(new SCDungeonsEnter { Result = outcome.Code, DungeonsId = req.DungeonsId });

        return Task.FromResult(new SCDungeonsEnter {
            Result = 0, DungeonsId = req.DungeonsId,
            ContinuousTimes = ctx.Player.Dungeons.Current!.ContinuousTimes
        });
    }
}
