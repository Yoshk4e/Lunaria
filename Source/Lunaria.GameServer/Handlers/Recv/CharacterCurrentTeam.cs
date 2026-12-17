using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterCurrentTeam
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCharacterCurTeamReq)]
    public Task<SCCharacterCurTeamRsp> OnPacket(NetContext ctx, CSCharacterCurTeamReq req) =>
        Task.FromResult(new SCCharacterCurTeamRsp {
            Result = 0,
            CurTeam = ctx.Player.CurrentTeamData()
        });
}
