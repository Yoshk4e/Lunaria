using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCrafting
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsComposeGetRecipes)]
    public Task<SCComposeGetRecipes> Recipes(NetContext ctx, CSComposeGetRecipes req) => Task.FromResult(ctx.Player.CraftingRecipes());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsComposeExecute)]
    public Task<SCComposeExecute> Compose(NetContext ctx, CSComposeExecute req) => Task.FromResult(ctx.Player.Compose(req));
}
