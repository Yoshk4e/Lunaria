using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterOverrides
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCharacterOverrideListReq)]
    public Task<SCCharacterOverrideListRsp> OnPacket(NetContext ctx, CSCharacterOverrideListReq req)
    {
        // Profiles exist, but the recovered battle table has no activation mappings.
        return Task.FromResult(new SCCharacterOverrideListRsp { Result = 0 });
    }
}
