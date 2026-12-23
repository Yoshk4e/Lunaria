using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleFurniture
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFurnitureGetInventoryReq)]
    public Task<SCFurnitureGetInventoryRsp> Data(NetContext ctx, CSFurnitureGetInventoryReq req) =>
        Task.FromResult(ctx.Player.FurnitureInventory());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsFurnitureSaveHousePlacementReq)]
    public Task<SCFurnitureSaveHousePlacementRsp> Save(NetContext ctx, CSFurnitureSaveHousePlacementReq req) =>
        Task.FromResult(ctx.Player.SaveHouseFurniture(req));
}
