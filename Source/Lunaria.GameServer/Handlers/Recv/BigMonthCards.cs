using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleBigMonthCards
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBigMonthCardPeriodReq)]
    public Task<SCBigMonthCardPeriodRsp> Period(NetContext ctx, CSBigMonthCardPeriodReq req) =>
        Task.FromResult(ctx.Player.BigMonthCardPeriodData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBigMonthCardDataReq)]
    public Task<SCBigMonthCardDataRsp> Data(NetContext ctx, CSBigMonthCardDataReq req) => Task.FromResult(ctx.Player.BigMonthCardData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBigMonthCardBuyLevelReq)]
    public Task<SCBigMonthCardBuyLevelRsp> BuyLevels(NetContext ctx, CSBigMonthCardBuyLevelReq req) =>
        Task.FromResult(ctx.Player.BuyBigMonthCardLevels(req.BuyLevel));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBigMonthCardClaimAwardReq)]
    public Task<SCBigMonthCardClaimAwardRsp> Claim(NetContext ctx, CSBigMonthCardClaimAwardReq req) =>
        Task.FromResult(ctx.Player.ClaimBigMonthCardRewards(req.Level, req.ClaimAuto));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBigMonthCardClaimEventExpReq)]
    public Task<SCBigMonthCardClaimEventExpRsp> Experience(NetContext ctx, CSBigMonthCardClaimEventExpReq req) =>
        Task.FromResult(ctx.Player.ClaimBigMonthCardEvents(req.EventId, req.ClaimAuto));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMonthlyCardRewardStatusReq)]
    public Task<SCMonthlyCardRewardStatusRSP> MonthlyData(NetContext ctx, CSMonthlyCardRewardStatusREQ req) =>
        Task.FromResult(ctx.Player.MonthlyPurchaseRewardData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsMonthlyCardRewardClaimReq)]
    public Task<SCMonthlyCardRewardClaimRsp> MonthlyClaim(NetContext ctx, CSMonthlyCardRewardClaimReq req) =>
        Task.FromResult(ctx.Player.ClaimMonthlyPurchaseReward());
}
