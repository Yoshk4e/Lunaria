using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleProfileQueries(ProfileRepository profiles, SocialRepository social)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileFullDataReq)]
    public Task<SCProfileFullDataRsp> Full(NetContext ctx, CSProfileFullDataReq req) => Task.FromResult(ctx.Player.FullProfile());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileQueryReq)]
    public async Task<SCProfileQueryRsp> Query(NetContext ctx, CSProfileQueryReq req)
    {
        if (req.UidList.Count > (int)EnmSizeLimit.MaxProfileQueryBatchNum)
            return new SCProfileQueryRsp { Result = (int)EnmTextCode.EnmTextProfileQueryTooMany };

        var reply = new SCProfileQueryRsp();
        var loaded = new Dictionary<ulong, Player?>();

        foreach (var uid in req.UidList)
        {
            if (!loaded.TryGetValue(uid, out var target))
            {
                target = await ReadAsync(ctx, uid).ConfigureAwait(false);
                loaded[uid] = target;
            }
            var code = await AccessCodeAsync(ctx, target);
            reply.QueryResultList.Add(new ProfileQueryResult { Result = code, ProfileData = code == 0 ? target!.ProfileData() : null });
        }
        return reply;
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileQueryDisplayCharactersReq)]
    public async Task<SCProfileQueryDisplayCharactersRsp> Characters(NetContext ctx, CSProfileQueryDisplayCharactersReq req)
    {
        if (req.DisplayCharacterIdList.Count > (int)EnmSizeLimit.MaxProfileDisplayCharacterNum)
            return new SCProfileQueryDisplayCharactersRsp { Result = (int)EnmTextCode.EnmTextProfileQueryTooMany, Uid = req.Uid };

        var target = await ReadAsync(ctx, req.Uid).ConfigureAwait(false);
        var code = await AccessCodeAsync(ctx, target);
        var reply = new SCProfileQueryDisplayCharactersRsp { Result = code, Uid = req.Uid };
        if (code == 0) reply.QueryResultList.AddRange(req.DisplayCharacterIdList.Select(target!.ProfileCharacter));
        return reply;
    }

    private Task<Player?> ReadAsync(NetContext ctx, ulong uid) => ctx.Player.Roles.Active()?.Id is {} active && uid == (ulong)active ?
        Task.FromResult(ctx.Player.HasProfile ? ctx.Player : null) :
        profiles.ReadAsync(uid);

    private async Task<int> AccessCodeAsync(NetContext ctx, Player? target)
    {
        if (target is null) return (int)EnmTextCode.EnmTextProfileQueryNotFound;

        var role = ctx.Player.Roles.Active()!.Id;
        var peer = target.Roles.Active()!.Id;
        var rows = await social.ReadAsync(role);

        return target.ProfileAccessCode(ctx.Player,
            rows.Any(row => row.RoleId == role && row.PeerId == peer && row.Kind == SocialRelationKind.Friend));
    }
}
