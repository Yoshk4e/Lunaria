using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleButlerSkills
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseInteriorDataReq)]
    public Task<SCHouseInteriorDataRsp> Interior(NetContext ctx, CSHouseInteriorDataReq req) =>
        Task.FromResult(ctx.Player.ButlerInteriorData(req.HouseId, req.UseTeleportSkill));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDungeonsSweepReq)]
    public Task<SCDungeonsSweepRsp> Sweep(NetContext ctx, CSDungeonsSweepReq req) =>
        Task.FromResult(ctx.Player.SweepDungeon(req.DungeonsId, req.Count));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsStationInteriorResidentReq)]
    public Task<SCStationInteriorResidentRsp> Residents(NetContext ctx, CSStationInteriorResidentReq req) =>
        Task.FromResult(ctx.Player.SetHouseResidents(req.HouseId, req.CharUid, req.HousekeeperCharUid));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseButlerInfoReq)]
    public Task<SCHouseButlerInfoRsp> Query(NetContext ctx, CSHouseButlerInfoReq req) => Task.FromResult(ctx.Player.ButlerInfo(req.HouseId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseButlerUpgradeSkillReq)]
    public Task<SCHouseButlerUpgradeSkillRsp> Upgrade(NetContext ctx, CSHouseButlerUpgradeSkillReq req) =>
        Task.FromResult(ctx.Player.UpgradeButlerSkill(req.SkillGroup));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseButlerClaimPeriodicReq)]
    public Task<SCHouseButlerClaimPeriodicRsp> Claim(NetContext ctx, CSHouseButlerClaimPeriodicReq req)
    {
        if (req.SkillGroup == 0)
            return Task.FromResult(new SCHouseButlerClaimPeriodicRsp { Result = (int)EnmTextCode.EnmTextInvalidArgs, HouseId = req.HouseId });

        var outcome = ctx.Player.ClaimButlerPeriodic(req.HouseId, req.SkillGroup);

        return Task.FromResult(new SCHouseButlerClaimPeriodicRsp
            { Result = outcome.Result, HouseId = req.HouseId, Claimed = outcome.Claimed.FirstOrDefault() });
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsHouseButlerClaimAllPeriodicReq)]
    public Task<SCHouseButlerClaimAllPeriodicRsp> ClaimAll(NetContext ctx, CSHouseButlerClaimAllPeriodicReq req)
    {
        var outcome = ctx.Player.ClaimButlerPeriodic(req.HouseId);

        return Task.FromResult(new SCHouseButlerClaimAllPeriodicRsp
            { Result = outcome.Result, HouseId = req.HouseId, Claimed = { outcome.Claimed } });
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsIntelRiskValueReq)]
    public Task<SCIntelRiskValueRsp> Risk(NetContext ctx, CSIntelRiskValueReq req) => Task.FromResult(ctx.Player.IntelRiskData());
}
