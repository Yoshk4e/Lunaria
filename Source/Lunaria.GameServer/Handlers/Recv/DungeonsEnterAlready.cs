using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDungeonsEnterAlready
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDungeonsEnterAlready)]
    public Task<SCDungeonsEnterAlready> OnPacket(NetContext ctx, CSDungeonsEnterAlready req)
    {
        return Task.FromResult(ctx.Player.CurrentDungeonData());
    }
}
