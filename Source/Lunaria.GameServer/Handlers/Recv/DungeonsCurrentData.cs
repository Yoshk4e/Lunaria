using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDungeonsCurrentData
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDungeonsCurrentData)]
    public Task<SCDungeonsCurrentData> OnPacket(NetContext ctx, CSDungeonsCurrentData req)
    {
        if (req.Info is {} info)
        {
            var result = ctx.Player.AdoptDungeonCurrent(info);

            if (result != 0)
                return Task.FromResult(new SCDungeonsCurrentData { Result = result });
        }

        return Task.FromResult(new SCDungeonsCurrentData {
            Result = 0,
            Info = ctx.Player.Dungeons.ToCurrentData()
        });
    }
}
