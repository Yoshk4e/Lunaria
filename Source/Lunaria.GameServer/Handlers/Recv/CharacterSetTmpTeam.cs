using Lunaria.Game.Characters;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterSetTmpTeam
{
    [RequireLogin(Reply = typeof(SCSetTmpTeamRsp))]
    [GameHandler(EClientServerCmds.CsSetTmpTeamReq)]
    public async Task OnPacket(NetContext ctx, CSSetTmpTeamReq req)
    {
        var code = ctx.Player.SetTemporaryTeam((EnmTmpTeamType)req.TeamType, req.TeamSrc);
        await ctx.SendAsync(new SCSetTmpTeamRsp {
            Result = code, TeamType = req.TeamType, TeamSrc = req.TeamSrc?.Clone(), CurTeam = ctx.Player.CurrentTeamData()
        }).ConfigureAwait(false);

        // SendAsync flushes queued notifications before its reply. Queue removal only after the party reply.
        if (code == 0) ctx.Player.ReleaseExpiredTrials();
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
