using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedProgress
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedTalentReq)]
    public Task<SCWantedTalentRsp> Talents(NetContext ctx, CSWantedTalentReq req) => Task.FromResult(ctx.Player.WantedTalents());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedTalentActiveReq)]
    public Task<SCWantedTalentActiveRsp> Activate(NetContext ctx, CSWantedTalentActiveReq req) =>
        Task.FromResult(ctx.Player.ActivateWantedTalent(req.NodeId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedTalentResetReq)]
    public Task<SCWantedTalentResetRsp> Reset(NetContext ctx, CSWantedTalentResetReq req) =>
        Task.FromResult(ctx.Player.ResetWantedTalent(req.TalentId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedCreditData)]
    public Task<SCWantedCreditData> Credit(NetContext ctx, CSWantedCreditData req) => Task.FromResult(ctx.Player.WantedCredit());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedCreditClaim)]
    public async Task<SCWantedCreditClaim> Claim(NetContext ctx, CSWantedCreditClaim req)
    {
        var result = ctx.Player.ClaimWantedCredit(req.AwardId);
        if (result.Result == 0) await ctx.NotifyAsync(result.Delivery.Presentation).ConfigureAwait(false);
        return new() { Result = result.Result, AwardId = req.AwardId };
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedCreditClaimAll)]
    public async Task<SCWantedCreditClaimAll> ClaimAll(NetContext ctx, CSWantedCreditClaimAll req)
    {
        var result = ctx.Player.ClaimWantedCredit(null);
        if (result.Result == 0) await ctx.NotifyAsync(result.Delivery.Presentation).ConfigureAwait(false);
        return new() { Result = result.Result, CreditClaimed = { result.Claimed } };
    }
}
