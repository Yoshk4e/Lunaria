using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDungeonsProgress
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDungeonsSelectRewardReq)]
    public Task<SCDungeonsSelectRewardRsp> Select(NetContext ctx, CSDungeonsSelectRewardReq req) =>
        Task.FromResult(ctx.Player.SelectDungeonReward(req.DungeonsId, req.SelectDropId, req.ContinuousTimes));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDungeonsReplay)]
    public Task<SCDungeonsReplay> Replay(NetContext ctx, CSDungeonsReplay req) =>
        Task.FromResult(ctx.Player.ReplayDungeon(req.DungeonsId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDungeonsGroupUnlockReq)]
    public Task<SCDungeonsGroupUnlockRsp> Unlock(NetContext ctx, CSDungeonsGroupUnlockReq req) =>
        Task.FromResult(ctx.Player.UnlockDungeonGroup(req.DungeonsGroupId));
}
