using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandlePlayerLevelRewards
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsPlayerLevelRewardDataReq)]
    public Task<SCPlayerLevelRewardDataRsp> Query(NetContext ctx, CSPlayerLevelRewardDataReq req) =>
        Task.FromResult(ctx.Player.PlayerLevelRewardData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsPlayerLevelRewardClaimReq)]
    public Task<SCPlayerLevelRewardClaimRsp> Claim(NetContext ctx, CSPlayerLevelRewardClaimReq req) =>
        Task.FromResult(ctx.Player.ClaimPlayerLevelRewards());
}
