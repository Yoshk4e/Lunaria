using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedNpcInteract
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedNpcInteractReq)]
    public async Task<SCWantedNpcInteractRsp> OnPacket(NetContext ctx, CSWantedNpcInteractReq req)
    {
        var outcome = ctx.Player.InteractWantedNpc(req.NpcId);

        if (outcome.Result == 0)
        {
            // The client places the doors in the room of the step it knows, so the step comes before the NPCs of the new room.
            if (outcome.Step is {} step) await ctx.SendAheadOfAsync<SCWantedNpcNtf>(step).ConfigureAwait(false);
            await ctx.NotifyAsync(outcome.Delivery.Presentation).ConfigureAwait(false);
        }
        return new SCWantedNpcInteractRsp { Result = outcome.Result, NpcId = req.NpcId };
    }
}
