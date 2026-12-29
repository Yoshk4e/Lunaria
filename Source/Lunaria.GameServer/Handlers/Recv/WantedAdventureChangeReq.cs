using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedAdventureChangeReq
{
    [RequireLogin(Reply = typeof(SCWantedAdventureChangeRes))]
    [GameHandler(EClientServerCmds.CsWantedAdventureChangeReq)]
    public async Task OnPacket(NetContext ctx, CSWantedAdventureChangeReq req)
    {
        var outcome = ctx.Player.ResolveWantedAdventure(
            req.AdventureId, req.ContentId, req.DialogId);

        if (outcome.Result != 0)
        {
            await ctx.SendAsync(new SCWantedAdventureChangeRes { Result = outcome.Result }).ConfigureAwait(false);
            return;
        }

        // The dialogue ends on the reply, so its NPC leaves the room afterwards.
        await ctx.SendAheadOfAsync<SCWantedNpcNtf>(new SCWantedAdventureChangeRes {
            Result = 0,
            Adventure = new CmdWantedOneAdventure {
                AdventureId = req.AdventureId,
                ContentId = req.ContentId,
                DialogId = req.DialogId,
                OptionResult = outcome.OptionResult
            }
        }).ConfigureAwait(false);

        if (outcome.Completed && outcome.Delivery.HasChanges)
        {
            await ctx.NotifyAsync(outcome.Delivery.Presentation).ConfigureAwait(false);
        }

        if (outcome.Step is { } step)
            await ctx.NotifyAsync(step).ConfigureAwait(false);
    }
}
