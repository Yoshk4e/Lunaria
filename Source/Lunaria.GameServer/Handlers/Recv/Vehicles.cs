using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleVehicles
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsVehicleDataReq)]
    public Task<SCVehicleDataRsp> Query(NetContext ctx, CSVehicleDataReq req) => Task.FromResult(ctx.Player.VehicleData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsVehicleChangeReq)]
    public Task<SCVehicleChangeRsp> Change(NetContext ctx, CSVehicleChangeReq req) =>
        Task.FromResult(ctx.Player.ChangeVehicle(req.Uid, req.SkinId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsVehicleHorseParamReq)]
    public Task<SCVehicleHorseParamRsp> Horse(NetContext ctx, CSVehicleHorseParamReq req) => Task.FromResult(ctx.Player.VehicleHorseParams());
}
