using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleClientRecords
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFavoriteGameplayFullReq)]
    public Task<SCFavoriteGameplayFullRsp> Favorites(NetContext ctx, CSFavoriteGameplayFullReq req) =>
        Task.FromResult(new SCFavoriteGameplayFullRsp { FavoriteIds = { ctx.Player.FavoriteGameplayIds } });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFavoriteGameplayChangeReq)]
    public Task<SCFavoriteGameplayChangeRsp> Favorite(NetContext ctx, CSFavoriteGameplayChangeReq req) =>
        Task.FromResult(ctx.Player.ChangeFavoriteGameplay(req.EntryId, req.IsAdd));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTextMaskQueryReq)]
    public Task<SCTextMaskQueryRsp> Masks(NetContext ctx, CSTextMaskQueryReq req) =>
        Task.FromResult(new SCTextMaskQueryRsp { Ids = { ctx.Player.RevealedTextMaskIds } });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTextMaskAddReq)]
    public Task<SCTextMaskAddRsp> Mask(NetContext ctx, CSTextMaskAddReq req) => Task.FromResult(ctx.Player.AddTextMaskRecords(req.Ids));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFollowRewardReq)]
    public Task<SCFollowRewardRsp> FollowData(NetContext ctx, CSFollowRewardReq req) => Task.FromResult(ctx.Player.FollowRewards.Query());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFollowReportReq)]
    public Task<SCFollowReportRsp> Follow(NetContext ctx, CSFollowReportReq req) =>
        Task.FromResult(ctx.Player.FollowRewards.Report(req.FollowIds));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFollowRewardClaimReq)]
    public Task<SCFollowRewardClaimRsp> Claim(NetContext ctx, CSFollowRewardClaimReq req) =>
        Task.FromResult(ctx.Player.ClaimFollowRewards(req.RewardIds));
}
