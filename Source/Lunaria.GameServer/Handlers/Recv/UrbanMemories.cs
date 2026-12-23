using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleUrbanMemories
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUrbanMemoryGetData)]
    public Task<SCUrbanMemoryGetData> Data(NetContext ctx, CSUrbanMemoryGetData req) => Task.FromResult(ctx.Player.UrbanMemoryData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUrbanMemoryObserveRequest)]
    public Task<SCUrbanMemoryObserveResponse> Observe(NetContext ctx, CSUrbanMemoryObserveRequest req) =>
        Task.FromResult(ctx.Player.ObserveMemory(req.ObserveCfgId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUrbanMemoryReadBookRequest)]
    public Task<SCUrbanMemoryReadBookResponse> Read(NetContext ctx, CSUrbanMemoryReadBookRequest req) =>
        Task.FromResult(ctx.Player.ReadMemoryBook(req.BookItemId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUrbanMemorySubmitRequest)]
    public Task<SCUrbanMemorySubmitResponse> Submit(NetContext ctx, CSUrbanMemorySubmitRequest req) => Task.FromResult(
        ctx.Player.SubmitUrbanMemory(req.UrbanMemoryId, req.SubmitItems.Select(item => new ItemGrant(item.ItemId, item.Count)).ToArray()));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUrbanMemoryClaimLevelRewardRequest)]
    public Task<SCUrbanMemoryClaimLevelRewardResponse> Claim(NetContext ctx, CSUrbanMemoryClaimLevelRewardRequest req) =>
        Task.FromResult(ctx.Player.ClaimUrbanMemoryRewards(req.UrbanMemoryId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUrbanMemoryGetTrackReq)]
    public Task<SCUrbanMemoryGetTrackRsp> Track(NetContext ctx, CSUrbanMemoryGetTrackReq req) =>
        Task.FromResult(ctx.Player.UrbanMemoryTrack());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsUrbanMemorySetTrackReq)]
    public Task<SCUrbanMemorySetTrackRsp> SetTrack(NetContext ctx, CSUrbanMemorySetTrackReq req) =>
        Task.FromResult(ctx.Player.SetUrbanMemoryTrack(req.TrackedCoreCollectionId));
}
