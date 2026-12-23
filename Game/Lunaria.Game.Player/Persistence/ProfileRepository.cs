using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Microsoft.EntityFrameworkCore;

namespace Lunaria.Game.Player.Persistence;

public sealed class ProfileRepository(
    IDbContextFactory<GameDbContext> factory,
    GameData assets,
    CharacterRepository characters,
    MotiveRepository motives
)
{
    public async Task<Player?> ReadAsync(ulong uid, CancellationToken cancellationToken = default)
    {
        if (uid == 0 || uid > long.MaxValue) return null;

        var id = (long)uid;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id && row.Initialized, cancellationToken);
        if (role is null) return null;

        var json = await RoleSaveRepository.ReadDocumentAsync(db, id, cancellationToken);
        if (json is null) return null;

        var snapshot = new Player(0, assets);

        snapshot.Roles.Load([
            new RoleRow(role.Id, role.AccountId, role.Slot, role.Name, role.SecondName, role.Gender,
                role.Initialized, role.NameCode, role.NextRenameTime, role.NextSecondRenameTime, role.LastLoginAt)
        ]);
        snapshot.Roles.SetActive(id);
        var (roster, _) = await characters.LoadAsync(db, id, cancellationToken);
        snapshot.Characters.Load(roster);
        snapshot.Motives.Load(await motives.LoadAsync(db, id, cancellationToken));
        // Read the committed snapshot without login rewards, timers or another session's mutable state.
        RoleSaveMapper.Apply(snapshot, RoleSaveMigrations.Read(json));
        await transaction.CommitAsync(cancellationToken);
        return snapshot;
    }
}
