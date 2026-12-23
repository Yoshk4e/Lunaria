using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleAffinityMemories
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityMemoirEventList)]
    public Task<SCResAffinityMemoirEventList> List(NetContext ctx, CSReqAffinityMemoirEventList req) =>
        Task.FromResult(ctx.Player.AffinityMemories());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityReadMemoirEvent)]
    public Task<SCResAffinityReadMemoirEvent> Read(NetContext ctx, CSReqAffinityReadMemoirEvent req) => Task.FromResult(
        ctx.Player.ReadAffinityMemories(req.CharUid, req.Ids.ToArray()));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityMemoirFavorite)]
    public Task<SCResAffinityMemoirFavorite> Favorite(NetContext ctx, CSReqAffinityMemoirFavorite req) => Task.FromResult(
        ctx.Player.FavoriteAffinityMemory(req.CharUid, req.Id, req.IsFavorite));
}
