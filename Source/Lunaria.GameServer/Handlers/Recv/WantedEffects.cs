using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedEffects
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedAwardRefreshReq)]
    public Task<SCWantedAwardRefreshRsp> Refresh(NetContext ctx, CSWantedAwardRefreshReq req) => Task.FromResult(
        ctx.Player.RefreshWantedAward(req.WantedId, req.AwardId, req.AwardUid));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedEffectReq)]
    public Task<SCWantedEffectRsp> Effects(NetContext ctx, CSWantedEffectReq req) => Task.FromResult(
        ctx.Player.Wanted.MatchesPoster(req.WantedId) ?
            new SCWantedEffectRsp { Result = 0, EffectIds = { ctx.Player.Wanted.ActiveEffectIds } } :
            new SCWantedEffectRsp { Result = (int)EnmTextCode.EnmTextWantedNotInWanted });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedAwardDataReq)]
    public Task<SCWantedAwardDataRsp> Awards(NetContext ctx, CSWantedAwardDataReq req) => Task.FromResult(
        ctx.Player.Wanted.MatchesRun(req.WantedId) ?
            new SCWantedAwardDataRsp
                { Result = 0, WantedId = req.WantedId, AwardList = { ctx.Player.Wanted.ToInsideData()!.StepData.AwardList } } :
            new SCWantedAwardDataRsp { Result = (int)EnmTextCode.EnmTextWantedNotInWanted, WantedId = req.WantedId });
}
