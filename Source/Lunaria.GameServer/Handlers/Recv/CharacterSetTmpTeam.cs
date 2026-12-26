using Lunaria.Game.Characters;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterSetTmpTeam
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsSetTmpTeamReq)]
    public async Task<SCSetTmpTeamRsp> OnPacket(NetContext ctx, CSSetTmpTeamReq req)
    {
        var code = ctx.Player.SetTemporaryTeam((EnmTmpTeamType)req.TeamType, req.TeamSrc);
        await ctx.FlushGameplayChangesAsync().ConfigureAwait(false);
        // Queued after the flush, so the removal follows the reply that switches the client to its new party.
        ctx.Player.ReleaseExpiredTrials();
        return new SCSetTmpTeamRsp {
            Result = code, TeamType = req.TeamType, TeamSrc = req.TeamSrc?.Clone(), CurTeam = ctx.Player.CurrentTeamData()
        };
    }
}

public sealed class HandleTmpCharacterList
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsTmpCharacterListReq)]
    public async Task OnPacket(NetContext ctx, CSTmpCharacterListReq req)
    {
        var batches = ctx.Player.TemporaryCharacters().Chunk(TeamManager.MaxMembers).ToArray();
        // The list response clears the client's cache; send it before incremental batches.
        await ctx.SendAsync(new SCTmpCharacterListRsp { Result = 0, List = { batches.FirstOrDefault() ?? [] } }).ConfigureAwait(false);
        foreach (var batch in batches.Skip(1))
            await ctx.NotifyAsync(new SCTmpCharacterAddNtf { List = { batch } }).ConfigureAwait(false);
    }
}
