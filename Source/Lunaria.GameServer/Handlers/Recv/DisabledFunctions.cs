using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDisabledFunctions
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDisableFunctionList)]
    public Task<SCDisableFunctionList> OnPacket(NetContext ctx, CSDisableFunctionList req) =>
        Task.FromResult(ctx.Assets.FunctionDisable.Query());
}
