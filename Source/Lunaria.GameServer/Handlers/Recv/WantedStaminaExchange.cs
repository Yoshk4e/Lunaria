using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedStaminaExchange
{
    [RequireLogin(Reply = typeof(SCWantedStaminaExchange))]
    [GameHandler(EClientServerCmds.CsWantedStaminaExchange)]
    public async Task OnPacket(NetContext ctx, CSWantedStaminaExchange req)
    {
        var times = Math.Max(1u, req.Times);
        var (result, delivery, _, rounds) = ctx.Player.WantedStaminaExchange(req.WantedId, times);

        if (result != 0)
        {
            await ctx.SendAsync(new SCWantedStaminaExchange { Result = result }).ConfigureAwait(false);
            return;
        }

        // The window of the chest closes on the reply, so the chest leaves the room afterwards.
        await ctx.SendAheadOfAsync<SCWantedNpcNtf>(new SCWantedStaminaExchange {
            Times = times, Rounds = { rounds },
            StaminaWeekFreeRemaining = ctx.Assets.Wanted.StaminaWeekFreeCount
        }).ConfigureAwait(false);

        if (delivery.HasChanges)
        {
            await ctx.NotifyAsync(delivery.Presentation.Where(message => message is not SCAwardShowNtf))
                .ConfigureAwait(false);
        }
    }
}
