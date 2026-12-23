using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedStaminaExchange
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedStaminaExchange)]
    public async Task<SCWantedStaminaExchange> OnPacket(NetContext ctx, CSWantedStaminaExchange req)
    {
        var times = Math.Max(1u, req.Times);
        var (result, delivery, _, rounds) = ctx.Player.WantedStaminaExchange(req.WantedId, times);

        if (result != 0)
            return new SCWantedStaminaExchange { Result = result };

        if (delivery.HasChanges)
        {
            await ctx.NotifyAsync(delivery.Presentation.Where(message => message is not SCAwardShowNtf))
                .ConfigureAwait(false);
        }

        var reply = new SCWantedStaminaExchange {
            Times = times, Rounds = { rounds },
            StaminaWeekFreeRemaining = ctx.Assets.Wanted.StaminaWeekFreeCount
        };
        return reply;
    }
}
