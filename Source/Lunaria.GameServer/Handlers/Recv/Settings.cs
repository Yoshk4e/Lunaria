using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleSettings
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqSetting)]
    public Task<SCResSetting> Query(NetContext ctx, CSReqSetting req) => Task.FromResult(ctx.Player.Settings.Query());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqSetSetting)]
    public Task<SCResSetSetting> Set(NetContext ctx, CSReqSetSetting req) =>
        Task.FromResult(new SCResSetSetting { Result = ctx.Player.Settings.Set(req) });
}
