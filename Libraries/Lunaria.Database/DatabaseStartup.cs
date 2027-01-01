using Microsoft.EntityFrameworkCore;

namespace Lunaria.Database;

public static class DatabaseStartup
{
    public static async Task InitializeDatabaseAsync(this DbContext db, CancellationToken cancellationToken = default)
    {
        // Open the configured database first. A missing PostgreSQL database is a deployment error.
        try
        {
            await db.Database.OpenConnectionAsync(cancellationToken);
        }
        catch (Exception error) when (error is Npgsql.NpgsqlException || error.InnerException is Npgsql.NpgsqlException)
        {
            throw new InvalidOperationException("Cannot open the configured PostgreSQL database. Check the database name, network and credentials.",
                error is Npgsql.NpgsqlException ? error : error.InnerException);
        }
        try
        {
            if (db.Database.IsSqlite())
            {
                await using var command = db.Database.GetDbConnection().CreateCommand();
                command.CommandText = "PRAGMA journal_mode = WAL";
                var mode = await command.ExecuteScalarAsync(cancellationToken);
                if (!string.Equals(mode as string, "wal", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("SQLite could not enable write-ahead logging.");
            }

            await db.Database.MigrateAsync(cancellationToken);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
