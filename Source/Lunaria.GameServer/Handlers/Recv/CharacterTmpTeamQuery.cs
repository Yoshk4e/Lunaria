using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterTmpTeamQuery
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCharacterTmpTeamQuery)]
    public async Task<SCCharacterTmpTeamQuery> OnPacket(NetContext ctx, CSCharacterTmpTeamQuery req)
    {
        var reply = new SCCharacterTmpTeamQuery { Result = 0, TeamType = req.TeamType };
        if (req.TeamSrc.Count > (int)EnmSizeLimit.MaxTmpTeamLen)
            return new SCCharacterTmpTeamQuery { Result = (int)EnmTextCode.EnmTextWrongParam, TeamType = req.TeamType };
        foreach (var source in req.TeamSrc)
        {
            var team = ctx.Player.QueryTemporaryTeam(req.TeamType, source.Src, source.SrcExt);
            if (team is null)
            {
                reply.Result = (int)EnmTextCode.EnmTextWrongParam;
                reply.TmpTeamData.Clear();
                break;
            }
            reply.TmpTeamData.Add(new TmpTeamData { TeamSrc = source.Clone(), TeamData = team });
        }
        await ctx.FlushGameplayChangesAsync().ConfigureAwait(false);
        return reply;
    }
}
