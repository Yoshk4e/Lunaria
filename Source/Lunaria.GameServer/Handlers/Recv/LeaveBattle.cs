using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleLeaveBattle(Lunaria.Game.Player.Persistence.BattleLogRepository reports)
{
    [RequireLogin(Reply = typeof(SCLeaveBattle))]
    [GameHandler(EClientServerCmds.CsLeaveBattle)]
    public async Task OnPacket(NetContext ctx, CSLeaveBattle req)
    {
        var refusal = ctx.Player.CurrentBattle?.Uid != req.BattleUid ? EnmTextCode.EnmTextBattleVerifyBattleUidMismatch
            : !await reports.HasReportAsync(ctx.Player.Roles.Active()!.Id, req.BattleUid) ? EnmTextCode.EnmTextBattleVerifyLogMissing
            : EnmTextCode.EnmTextOk;

        if (refusal != EnmTextCode.EnmTextOk)
        {
            await ctx.SendAsync(new SCLeaveBattle {
                Ret = (int)refusal, BattleUid = req.BattleUid,
                BattleType = req.BattleType, BattleFieldId = req.BattleFieldId
            });
            return;
        }
        var outcome = ctx.Player.LeaveBattle(req);
        var reborn = ctx.Player.Map.RebornPoint();

        await ctx.SendSnapshotAsync(new SCLeaveBattle {
            Ret = outcome.Result,
            BattleUid = req.BattleUid,
            BattleType = req.BattleType,
            BattleFieldId = req.BattleFieldId,
            BattleResult = req.BattleResult,
            // A wiped hotel (Wanted) battle is retried in place, so no respawn point is sent.
            ExtraInfo = req.BattleResult == EBattleResultType.EnmBattleResultTypeDeadFail
                        && req.BattleType is not (EBattleType.EnmBattleTypeWanted or EBattleType.EnmBattleTypeAbyss) ?
                new BattleExtraInfo {
                    RebornMapId = reborn.MapId,
                    RebornSavepoint = reborn.Savepoint
                } :
                null
        }).ConfigureAwait(false);

        // Sent right away: the client shows battle loot (reason 7) in its side panel without waiting for a later sync.
        if (outcome.BattleReward.HasChanges)
            await ctx.NotifyAsync(outcome.BattleReward.Presentation).ConfigureAwait(false);

        await ctx.NotifyAsync(outcome.Notifications).ConfigureAwait(false);

        if (outcome.WantedStepCompleted)
        {
            if (outcome.WantedReward.HasChanges)
            {
                await ctx.NotifyAsync(outcome.WantedReward.Presentation).ConfigureAwait(false);
            }

            if (ctx.Player.Wanted.ToStepNotification() is {} step)
                await ctx.NotifyAsync(step).ConfigureAwait(false);
        }
    }
}
