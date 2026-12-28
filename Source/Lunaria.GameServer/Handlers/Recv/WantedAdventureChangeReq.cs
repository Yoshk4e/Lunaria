using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedAdventureChangeReq
{
    [RequireLogin(Reply = typeof(SCWantedAdventureChangeRes))]
    [GameHandler(EClientServerCmds.CsWantedAdventureChangeReq)]
    public async Task OnPacket(NetContext ctx, CSWantedAdventureChangeReq req)
    {
        var (code, completed, step, delivery) = ctx.Player.ResolveWantedAdventure(
            req.AdventureId, req.ContentId, req.DialogId);

        if (code != 0)
        {
            await ctx.SendAsync(new SCWantedAdventureChangeRes { Result = code }).ConfigureAwait(false);
            return;
        }

        // The dialogue ends on the reply, so its NPC leaves the room afterwards.
        await ctx.SendAheadOfAsync<SCWantedNpcNtf>(new SCWantedAdventureChangeRes {
            Result = 0,
            Adventure = new CmdWantedOneAdventure {
                AdventureId = req.AdventureId,
                ContentId = req.ContentId,
                DialogId = req.DialogId,
                OptionResult = 0
            }
        }).ConfigureAwait(false);

        if (completed && delivery.HasChanges)
        {
            await ctx.NotifyAsync(delivery.Presentation).ConfigureAwait(false);
        }

        if (step is not null)
            await ctx.NotifyAsync(step).ConfigureAwait(false);
    }
}
