using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedChooseAward
{
    [RequireLogin(Reply = typeof(SCWantedChooseAward))]
    [GameHandler(EClientServerCmds.CsWantedChooseAward)]
    public async Task OnPacket(NetContext ctx, CSWantedChooseAward req)
    {
        var (result, finished, step) = ctx.Player.ChooseWantedAward(
            req.WantedId, req.StepAwardId, req.StepAwardUid, req.Award, req.ReplacedBionicsUniqid);

        if (result != 0)
        {
            await ctx.SendAsync(new SCWantedChooseAward {
                Result = result,
                StepAwardId = req.StepAwardId,
                StepAwardUid = req.StepAwardUid,
                Award = req.Award
            }).ConfigureAwait(false);
            return;
        }

        if (step is not null)
            await ctx.NotifyAsync(step).ConfigureAwait(false);

        // The reply closes the current choice, so the next one follows it.
        await ctx.SendAheadOfAsync<SCWantedAwardNtf>(new SCWantedChooseAward {
            Result = 0,
            StepAwardId = req.StepAwardId,
            StepAwardUid = req.StepAwardUid,
            Award = req.Award,
            Finish = finished
        }).ConfigureAwait(false);
    }
}
