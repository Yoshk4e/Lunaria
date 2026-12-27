using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterLevelBreak
{
    [RequireLogin(Reply = typeof(SCCharacterLevelBreak))]
    [GameHandler(EClientServerCmds.CsCharacterLevelBreak)]
    public async Task OnPacket(NetContext ctx, CSCharacterLevelBreak req)
    {
        SCCharacterLevelBreak Reject(int code)
        {
            return new SCCharacterLevelBreak {
                Result = code,
                CurrentData = ctx.Player.Characters.Get(req.InstId) is {} before ? ctx.Player.Characters.ToCharacterData(before) : null
            };
        }

        var code = ctx.Player.BreakCharacter(req.InstId);

        if (code != 0)
        {
            await ctx.SendAsync(Reject(code)).ConfigureAwait(false);
            return;
        }

        // The client reads the old break level when this reply arrives, as for a level up.
        await ctx.SendAheadOfAsync<SCCharacterUpdateNtf>(new SCCharacterLevelBreak {
            Result = 0,
            CurrentData = ctx.Player.Characters.ToCharacterData(ctx.Player.Characters.Get(req.InstId)!)
        }).ConfigureAwait(false);
    }
}
