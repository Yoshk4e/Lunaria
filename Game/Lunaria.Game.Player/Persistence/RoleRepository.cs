using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Player.Persistence;

public enum RoleNameTarget
{
    Protagonist,
    Twin
}

public sealed class RoleRepository(
    IDbContextFactory<GameDbContext> factory,
    ILogger<RoleRepository> logger
)
{
    public async Task<IReadOnlyList<RoleRow>> ListByAccountAsync(long accountId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        return await db.Roles.AsNoTracking()
            .Where(r => r.AccountId == accountId)
            .OrderBy(r => r.Id)
            .Select(r => new RoleRow(r.Id, r.AccountId, r.Slot, r.Name, r.SecondName, r.Gender, r.Initialized,
                r.NameCode, r.NextRenameTime, r.NextSecondRenameTime, r.LastLoginAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<RoleRow> CreateAsync(
        long accountId,
        long slot,
        string name,
        string secondName,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;

        var role = new Role {
            AccountId = accountId,
            Slot = slot,
            Name = name,
            SecondName = secondName,
            Gender = 0,
            Initialized = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Roles.Add(role);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsSlotTaken(ex))
        {
            throw new RoleRepositoryException(RoleRepositoryError.CapReached);
        }

        logger.LogInformation("role {RoleId} created for account {AccountId} in slot {Slot}", role.Id, accountId, slot);
        return ToRow(role);
    }

    public async Task SaveAsync(RoleState role, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await SaveAsync(db, role, cancellationToken).ConfigureAwait(false);
    }

    internal async Task SaveAsync(GameDbContext db, RoleState role, CancellationToken cancellationToken = default)
    {
        var row = await db.Roles.SingleOrDefaultAsync(r => r.Id == role.Id, cancellationToken);

        if (row is null)
            return;

        row.Name = role.Name;
        row.SecondName = role.SecondName;
        row.Gender = role.Gender;
        row.Initialized = role.Initialized;
        row.NameCode = role.NameCode;
        row.NextRenameTime = role.NextRenameTime;
        row.NextSecondRenameTime = role.NextSecondRenameTime;
        row.LastLoginAt = role.LastLoginAt;
        row.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<RoleRow> InitializeNamingAsync(
        long accountId,
        RoleState namedRole,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.Roles.SingleAsync(r => r.Id == namedRole.Id && r.AccountId == accountId, cancellationToken);

        if (!row.Initialized)
        {
            row.Name = namedRole.Name;
            row.SecondName = namedRole.SecondName;
            row.Gender = namedRole.Gender;
            row.NameCode = await AllocateNameCodeAsync(db, namedRole.Name, cancellationToken);
            row.Initialized = true;
            row.UpdatedAt = now.UtcDateTime;
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return ToRow(row);
    }

    public async Task<(EnmTextCode Result, RoleRow? Row)> RenameAsync(
        long accountId,
        long roleId,
        RoleNameTarget target,
        string name,
        DateTimeOffset now,
        TimeSpan interval,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.Roles.SingleOrDefaultAsync(r => r.Id == roleId && r.AccountId == accountId && r.Initialized, cancellationToken);
        if (row is null) return (EnmTextCode.EnmTextNotAccLogin, null);

        var twin = target == RoleNameTarget.Twin;
        var nextRenameTime = twin ? row.NextSecondRenameTime : row.NextRenameTime;
        if (nextRenameTime > now.ToUnixTimeSeconds()) return (EnmTextCode.EnmTextRenameInCooldown, ToRow(row));
        if (name == (twin ? row.SecondName : row.Name)) return (EnmTextCode.EnmTextRenameSameAsCurrent, null);
        if (name == (twin ? row.Name : row.SecondName)) return (EnmTextCode.EnmTextRoleNameSame, null);

        var deadline = now.Add(interval).ToUnixTimeSeconds();
        if (twin)
        {
            row.SecondName = name;
            row.NextSecondRenameTime = deadline;
        }
        else
        {
            row.NameCode = await AllocateNameCodeAsync(db, name, cancellationToken);
            row.Name = name;
            row.NextRenameTime = deadline;
        }
        row.UpdatedAt = now.UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (EnmTextCode.EnmTextOk, ToRow(row));
    }

    private static async Task<int> AllocateNameCodeAsync(GameDbContext db, string name, CancellationToken cancellationToken)
    {
        // SQLite already serializes writers. PostgreSQL must serialize allocation for the same citext name.
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended(lower({name}), 0))", cancellationToken);

        var lastCode = await db.Roles.Where(r => r.Initialized && r.Name == name)
            .MaxAsync(r => (int?)r.NameCode, cancellationToken) ?? 0;
        if (lastCode == int.MaxValue)
            throw new RoleRepositoryException(RoleRepositoryError.NameCodeExhausted);

        return lastCode + 1;
    }

    private static RoleRow ToRow(Role role) => new(role.Id, role.AccountId, role.Slot,
        role.Name, role.SecondName, role.Gender, role.Initialized, role.NameCode,
        role.NextRenameTime, role.NextSecondRenameTime, role.LastLoginAt);

    private static bool IsSlotTaken(DbUpdateException error) => error.InnerException switch {
        Npgsql.PostgresException pg => pg.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation
                                       && pg.ConstraintName == "IX_roles_account_id_slot",
        Microsoft.Data.Sqlite.SqliteException sqlite => sqlite.SqliteExtendedErrorCode == 2067
            && sqlite.Message.Contains("roles.account_id, roles.slot", StringComparison.Ordinal),
        _ => false
    };
}
