using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedAdventureChangeReq
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedAdventureChangeReq)]
    public async Task<SCWantedAdventureChangeRes> OnPacket(NetContext ctx, CSWantedAdventureChangeReq req)
    {
        var outcome = ctx.Player.ResolveWantedAdventure(
            req.AdventureId, req.ContentId, req.DialogId);

        if (outcome.Result != 0)
            return new SCWantedAdventureChangeRes { Result = outcome.Result };

        if (outcome.Completed && outcome.Delivery.HasChanges)
        {
            await ctx.NotifyAsync(outcome.Delivery.Presentation).ConfigureAwait(false);
        }

        if (outcome.Step is { } step)
            await ctx.NotifyAsync(step).ConfigureAwait(false);

        return new SCWantedAdventureChangeRes {
            Result = 0,
            Adventure = new CmdWantedOneAdventure {
                AdventureId = req.AdventureId,
                ContentId = req.ContentId,
                DialogId = req.DialogId,
                OptionResult = outcome.OptionResult
            }
        };
    }
}
