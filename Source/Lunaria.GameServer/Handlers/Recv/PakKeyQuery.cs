using Lunaria.GameServer.Net;
using Lunaria.GameServer.Services;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandlePakKeyQuery(GameServerOptions options)
{
    private readonly PakKeyCatalog _keys = PakKeyCatalog.Load(Path.Combine(options.AssetsDir, "pak-keys.json"));

    [RequireLogin(LoginRequirement.Account, Reply = typeof(SCPakKeyNtf))]
    [GameHandler(EClientServerCmds.CsPakKeyQuery)]
    public async Task OnPacket(NetContext ctx, CSPakKeyQuery req)
    {
        foreach (var response in _keys.Query(req))
            await ctx.NotifyAsync(response).ConfigureAwait(false);
    }
}
