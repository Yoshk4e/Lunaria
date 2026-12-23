using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCompendium
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCompendiumGetData)]
    public Task<SCCompendiumGetData> Data(NetContext ctx, CSCompendiumGetData req) => Task.FromResult(ctx.Player.CompendiumData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCompendiumAwardClaim)]
    public Task<SCCompendiumAwardClaim> Claim(NetContext ctx, CSCompendiumAwardClaim req) =>
        Task.FromResult(ctx.Player.ClaimCompendiumAward(req.AwardId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCompendiumAwardClaimAll)]
    public Task<SCCompendiumAwardClaimAll> ClaimAll(NetContext ctx, CSCompendiumAwardClaimAll req) =>
        Task.FromResult(ctx.Player.ClaimCompendiumAwards(req.CompendiumId));
}
