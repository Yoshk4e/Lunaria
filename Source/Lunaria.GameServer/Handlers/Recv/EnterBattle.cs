using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleEnterBattle
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsEnterBattle)]
    public Task<SCEnterBattle> OnPacket(NetContext ctx, CSEnterBattle req)
    {
        var code = ctx.Player.EnterBattle(req);
        var blackboard = code == 0 && req.BlackboardGroup != 0 ? ctx.Player.QueryBlackboards(req.BlackboardGroup) : null;

        return Task.FromResult(new SCEnterBattle {
            Ret = code,
            BattleUid = code == 0 ? ctx.Player.CurrentBattle!.Uid : 0,
            RandomSeed = code == 0 ? ctx.Player.CurrentBattle!.RandomSeed : 0,
            BlackboardGroup = code == 0 ? req.BlackboardGroup : 0,
            BlackboardChars = { blackboard?.Chars ?? [] },
            BattleType = req.BattleType,
            BattleFieldId = req.BattleFieldId
        });
    }
}
