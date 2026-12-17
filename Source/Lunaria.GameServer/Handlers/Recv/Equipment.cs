using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleEquipment
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentData)]
    public Task<SCEquipmentData> Data(NetContext ctx, CSEquipmentData req) =>
        Task.FromResult(ctx.Player.EquipmentData(req.Page));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentWear)]
    public Task<SCEquipmentWear> Wear(NetContext ctx, CSEquipmentWear req) =>
        Task.FromResult(ctx.Player.WearEquipment(req.Uid, req.OwnerUid));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentUnwear)]
    public Task<SCEquipmentUnWear> Unwear(NetContext ctx, CSEquipmentUnWear req) =>
        Task.FromResult(ctx.Player.UnwearEquipment(req.Uid, req.OwnerUid));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentLock)]
    public Task<SCEquipmentLock> Lock(NetContext ctx, CSEquipmentLock req) =>
        Task.FromResult(ctx.Player.LockEquipment(req.Uid, req.LockState));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentRefineReq)]
    public Task<SCEquipmentRefineRsp> Refine(NetContext ctx, CSEquipmentRefineReq req) =>
        Task.FromResult(ctx.Player.RefineEquipment(req.Uid, req.CostEquipUidList.ToArray(), req.CommonRefineItemCostCount));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentEnchantReq)]
    public Task<SCEquipmentEnchantRsp> Enchant(NetContext ctx, CSEquipmentEnchantReq req) =>
        Task.FromResult(ctx.Player.EnchantEquipment(req.Uid));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentEnchantConfirmReq)]
    public Task<SCEquipmentEnchantConfirmRsp> Confirm(NetContext ctx, CSEquipmentEnchantConfirmReq req) =>
        Task.FromResult(ctx.Player.ConfirmEquipmentEnchant(req.Uid, req.EnchantIndex));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEquipmentDecomposeReq)]
    public async Task<SCEquipmentDecomposeRsp> Decompose(NetContext ctx, CSEquipmentDecomposeReq req)
    {
        var outcome = ctx.Player.DecomposeEquipment(req.Uids.ToArray());
        if (outcome.Response.Result == 0)
            await ctx.NotifyAsync(outcome.Delivery.Presentation).ConfigureAwait(false);
        return outcome.Response;
    }
}
