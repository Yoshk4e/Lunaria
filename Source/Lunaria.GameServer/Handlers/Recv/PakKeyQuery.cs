using Lunaria.GameServer.Net;
using Lunaria.GameServer.Services;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandlePakKeyQuery(GameServerOptions options, ILogger<HandlePakKeyQuery> logger)
{
    private readonly PakKeyCatalog _defaultKeys = PakKeyCatalog.Load(Path.Combine(options.AssetsDir, "pak-keys.json"));
    private readonly PakKeyCatalog? _cnKeys = File.Exists(Path.Combine(options.AssetsDir, "cn_pak-keys.json"))
        ? PakKeyCatalog.Load(Path.Combine(options.AssetsDir, "cn_pak-keys.json"))
        : null;

    [RequireLogin(LoginRequirement.Account, Reply = typeof(SCPakKeyNtf))]
    [GameHandler(EClientServerCmds.CsPakKeyQuery)]
    public async Task OnPacket(NetContext ctx, CSPakKeyQuery req)
    {
        var region = req.Region.ToStringUtf8();
        var version = req.Version.ToStringUtf8();
        var useCn = _cnKeys is not null && region.StartsWith("cn", StringComparison.OrdinalIgnoreCase);
        var catalog = useCn ? _cnKeys! : _defaultKeys;

        logger.LogInformation(
            "CSPakKeyQuery: region={Region} version={Version} platform={Platform} catalog={Catalog}",
            region, version, req.Platform.ToStringUtf8(), useCn ? "cn_pak-keys.json" : "pak-keys.json");

        foreach (var response in catalog.Query(req))
            await ctx.NotifyAsync(response).ConfigureAwait(false);
    }
}
