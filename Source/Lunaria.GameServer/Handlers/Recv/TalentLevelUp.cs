using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleTalentLevelUp
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTalentLevelUp)]
    public async Task<SCTalentLevelUp> OnPacket(NetContext ctx, CSTalentLevelUp req)
    {
        var code = ctx.Player.LevelUpTalent(req.InstId, req.NodeId);
        await ctx.FlushGameplayChangesAsync().ConfigureAwait(false);

        return new SCTalentLevelUp {
            Result = code,
            InstId = req.InstId,
            NodeInfo = ctx.Player.Skills.TalentsOf(req.InstId).Node(req.NodeId).ToProto()
        };
    }
}
