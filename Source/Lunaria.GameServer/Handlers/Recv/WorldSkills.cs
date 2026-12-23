using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWorldSkills
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWorldSkillTreeDataReq)]
    public Task<SCWorldSkillTreeDataRsp> Data(NetContext ctx, CSWorldSkillTreeDataReq req) => Task.FromResult(ctx.Player.WorldSkills.Query());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWorldSkillTreeUpgradeNodeReq)]
    public Task<SCWorldSkillTreeUpgradeNodeRsp> Upgrade(NetContext ctx, CSWorldSkillTreeUpgradeNodeReq req) =>
        Task.FromResult(ctx.Player.UpgradeWorldSkill(req.NodeId, req.TreeType));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsLockPickingDataReq)]
    public Task<SCLockPickingDataRsp> LockData(NetContext ctx, CSLockPickingDataReq req) => Task.FromResult(ctx.Player.LockPickingData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsLockPickingActionReq)]
    public Task<SCLockPickingActionRsp> Action(NetContext ctx, CSLockPickingActionReq req) =>
        Task.FromResult(ctx.Player.LockPickingAction(req));
}
