using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandlePauseBattle
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsPauseBattle)]
    public Task<SCPauseBattle> OnPacket(NetContext ctx, CSPauseBattle req)
    {
        return Task.FromResult(new SCPauseBattle {
            Result = ctx.Player.CurrentBattle?.Uid == req.BattleUid ?
                ctx.Player.PauseBattle(req.BattleType, req.BattleFieldId, req.Pause) :
                (int)EnmTextCode.EnmTextBattleVerifyBattleUidMismatch,
            BattleUid = req.BattleUid,
            BattleType = req.BattleType,
            BattleFieldId = req.BattleFieldId,
            Pause = req.Pause
        });
    }
}
