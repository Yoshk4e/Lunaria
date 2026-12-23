using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Microsoft.EntityFrameworkCore;
using Msg;

namespace Lunaria.Game.Player.Persistence;

public sealed class SocialRepository(IDbContextFactory<GameDbContext> factory, GameData assets)
{
    public async Task<int> SetRemarkAsync(long role, long peer, byte[] remark)
    {
        await using var db = await factory.CreateDbContextAsync();

        var changed = await db.SocialRelations.Where(row => row.RoleId == role && row.PeerId == peer && row.Kind == SocialRelationKind.Friend)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Remark, remark));
        return changed == 0 ? (int)EnmTextCode.EnmTextFriendNotFriend : 0;
    }

    public async Task<ulong> LastActiveAsync(long role)
    {
        await using var db = await factory.CreateDbContextAsync();
        var time = await db.Roles.Where(row => row.Id == role).Select(row => (DateTime?)row.UpdatedAt).SingleOrDefaultAsync();
        return time is {} value ? checked((ulong)new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)).ToUnixTimeSeconds()) : 0;
    }

    public async Task<IReadOnlyList<SocialRelation>> ReadAsync(long role)
    {
        await using var db = await factory.CreateDbContextAsync();
        var cutoff = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - assets.Friends.ApplicationLifetime;

        return await db.SocialRelations.AsNoTracking().Where(row => (row.RoleId == role || row.PeerId == role)
                                                                    && (row.Kind != SocialRelationKind.Application || row.Since > cutoff))
            .ToArrayAsync();
    }

    public async Task<int> ApplyAsync(long role, long peer, DateTimeOffset now)
    {
        await using var db = await factory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var cutoff = now.ToUnixTimeSeconds() - assets.Friends.ApplicationLifetime;
        await db.SocialRelations.Where(row => row.Kind == SocialRelationKind.Application && row.Since <= cutoff).ExecuteDeleteAsync();
        var code = await PairCodeAsync(db, role, peer);
        if (code != 0) return code;

        if (await db.SocialRelations.FindAsync(role, peer, SocialRelationKind.Friend) is not null)
            return (int)EnmTextCode.EnmTextFriendAlreadyFriend;

        if (await db.SocialRelations.FindAsync(role, peer, SocialRelationKind.Application) is not null)
            return (int)EnmTextCode.EnmTextFriendApplyAlreadySent;

        if (await db.SocialRelations.FindAsync(peer, role, SocialRelationKind.Application) is {} reverse)
        {
            code = await CapacityCodeAsync(db, role, peer);
            if (code != 0) return code;

            db.SocialRelations.Remove(reverse);
            AddFriends(db, role, peer, now);
        } else
        {
            if (await db.SocialRelations.CountAsync(row => row.RoleId == role && row.Kind == SocialRelationKind.Application) >=
                assets.Friends.MaxApplications)
                return (int)EnmTextCode.EnmTextFriendApplySelfFull;

            if (await db.SocialRelations.CountAsync(row => row.PeerId == peer && row.Kind == SocialRelationKind.Application) >=
                assets.Friends.MaxApplications)
                return (int)EnmTextCode.EnmTextFriendApplyPeerFull;

            code = await CapacityCodeAsync(db, role, peer);
            if (code != 0) return code;

            db.SocialRelations.Add(new SocialRelation
                { RoleId = role, PeerId = peer, Kind = SocialRelationKind.Application, Since = now.ToUnixTimeSeconds() });
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return 0;
    }

    public async Task<bool> HandleAsync(long role, long peer, bool accept, DateTimeOffset now)
    {
        await using var db = await factory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var application = await db.SocialRelations.FindAsync(peer, role, SocialRelationKind.Application);
        if (application is null || application.Since <= now.ToUnixTimeSeconds() - assets.Friends.ApplicationLifetime) return false;
        if (accept && (await PairCodeAsync(db, role, peer) != 0 || await CapacityCodeAsync(db, role, peer) != 0)) return false;

        db.SocialRelations.Remove(application);
        if (accept) AddFriends(db, role, peer, now);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<int> RemoveAsync(long role, long peer)
    {
        await using var db = await factory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        if (!await db.SocialRelations.AnyAsync(row => row.RoleId == role && row.PeerId == peer && row.Kind == SocialRelationKind.Friend))
            return (int)EnmTextCode.EnmTextFriendNotFriend;

        await db.SocialRelations.Where(row => row.Kind == SocialRelationKind.Friend
                                              && (row.RoleId == role && row.PeerId == peer || row.RoleId == peer && row.PeerId == role))
            .ExecuteDeleteAsync();
        await transaction.CommitAsync();
        return 0;
    }

    public async Task<(int Code, bool WasFriend)> BlockAsync(long role, long peer, DateTimeOffset now)
    {
        await using var db = await factory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        if (await db.SocialRelations.FindAsync(role, peer, SocialRelationKind.Block) is not null)
            return ((int)EnmTextCode.EnmTextFriendAlreadyInBlacklist, false);

        if (await db.SocialRelations.CountAsync(row => row.RoleId == role && row.Kind == SocialRelationKind.Block) >=
            assets.Friends.MaxBlacklist)
            return ((int)EnmTextCode.EnmTextFriendBlacklistFull, false);

        var wasFriend = await db.SocialRelations.FindAsync(role, peer, SocialRelationKind.Friend) is not null;

        await db.SocialRelations.Where(row => row.Kind != SocialRelationKind.Block
                                              && (row.RoleId == role && row.PeerId == peer || row.RoleId == peer && row.PeerId == role))
            .ExecuteDeleteAsync();
        db.ChangeTracker.Clear();

        db.SocialRelations.Add(new SocialRelation
            { RoleId = role, PeerId = peer, Kind = SocialRelationKind.Block, Since = now.ToUnixTimeSeconds() });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return (0, wasFriend);
    }

    public async Task<int> UnblockAsync(long role, long peer)
    {
        await using var db = await factory.CreateDbContextAsync();

        return await db.SocialRelations.Where(row => row.RoleId == role && row.PeerId == peer && row.Kind == SocialRelationKind.Block)
            .ExecuteDeleteAsync() > 0 ?
            0 :
            (int)EnmTextCode.EnmTextFriendNotInBlacklist;
    }

    private async Task<int> CapacityCodeAsync(GameDbContext db, long role, long peer) =>
        await db.SocialRelations.CountAsync(row => row.RoleId == role && row.Kind == SocialRelationKind.Friend) >= assets.Friends.MaxFriends ?
            (int)EnmTextCode.EnmTextFriendSelfFull :
            await db.SocialRelations.CountAsync(row => row.RoleId == peer && row.Kind == SocialRelationKind.Friend) >=
            assets.Friends.MaxFriends ?
                (int)EnmTextCode.EnmTextFriendPeerFull :
                0;

    private static async Task<int> PairCodeAsync(GameDbContext db, long role, long peer)
    {
        if (role == peer) return (int)EnmTextCode.EnmTextFriendTargetIsSelf;
        if (!await db.Roles.AnyAsync(row => row.Id == peer && row.Initialized)) return (int)EnmTextCode.EnmTextSnsRoleNotExist;

        if (await db.SocialRelations.FindAsync(role, peer, SocialRelationKind.Block) is not null)
            return (int)EnmTextCode.EnmTextFriendInMyBlacklist;

        return await db.SocialRelations.FindAsync(peer, role, SocialRelationKind.Block) is not null ?
            (int)EnmTextCode.EnmTextFriendInPeerBlacklist :
            0;
    }

    private static void AddFriends(GameDbContext db, long role, long peer, DateTimeOffset now) => db.SocialRelations.AddRange(
        new SocialRelation { RoleId = role, PeerId = peer, Kind = SocialRelationKind.Friend, Since = now.ToUnixTimeSeconds() },
        new SocialRelation { RoleId = peer, PeerId = role, Kind = SocialRelationKind.Friend, Since = now.ToUnixTimeSeconds() });
}
