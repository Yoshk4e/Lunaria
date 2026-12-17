using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterUpdateTmpTeam
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCharacterUpdateTmpTeam)]
    public Task<SCCharacterUpdateTmpTeam> OnPacket(NetContext ctx, CSCharacterUpdateTmpTeam req) =>
        Task.FromResult(ctx.Player.UpdateTemporaryTeams(req.TeamType, req.TmpTeamData));
}
