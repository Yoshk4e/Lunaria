using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lunaria.Database;

public sealed class DatabaseOptions
{
    public string Provider { get; set; } = "";
    public string SqlitePath { get; set; } = "";
    public string? PostgresUrl { get; set; }
    public int MaxConnections { get; set; } = 20;
    public int ConnectTimeoutSeconds { get; set; } = 5;

    public void Configure(DbContextOptionsBuilder options, string root, string? postgresMigrations = null)
    {
        if (string.Equals(Provider, "PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            var connection = PostgresConnectionString();
            options.UseNpgsql(connection, postgres => {
                if (postgresMigrations is not null)
                    postgres.MigrationsAssembly(postgresMigrations);
            });
            return;
        }

        if (!string.Equals(Provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Database.Provider must be PostgreSQL or Sqlite.");
        if (!string.IsNullOrWhiteSpace(PostgresUrl))
            throw new InvalidOperationException("PostgresUrl is set but Database.Provider is Sqlite. Select PostgreSQL or remove the URL.");
        if (string.IsNullOrWhiteSpace(SqlitePath))
            throw new InvalidOperationException("SQLite requires Database.SqlitePath.");

        options.UseSqlite(new SqliteConnectionStringBuilder {
            DataSource = Path.GetFullPath(SqlitePath, root),
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ConnectionString);
    }

    private string PostgresConnectionString()
    {
        if (string.IsNullOrWhiteSpace(PostgresUrl) || MaxConnections <= 0 || ConnectTimeoutSeconds <= 0)
            throw new InvalidOperationException("PostgreSQL requires PostgresUrl, positive MaxConnections and ConnectTimeoutSeconds.");

        try
        {
            var connection = PostgresUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
                             PostgresUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
                ? ParseUri(new Uri(PostgresUrl, UriKind.Absolute))
                : new NpgsqlConnectionStringBuilder(PostgresUrl);
            if (string.IsNullOrWhiteSpace(connection.Host) || string.IsNullOrWhiteSpace(connection.Database) ||
                connection.MinPoolSize > MaxConnections)
                throw new ArgumentException();

            connection.MaxPoolSize = MaxConnections;
            connection.Timeout = ConnectTimeoutSeconds;
            return connection.ConnectionString;
        }
        catch (Exception error) when (error is ArgumentException or FormatException or OverflowException or KeyNotFoundException)
        {
            // Driver parsing exceptions may include the supplied credentials.
            throw new InvalidOperationException("Invalid Database.PostgresUrl. Specify a PostgreSQL URI or Npgsql connection string with host and database.");
        }
    }

    private static NpgsqlConnectionStringBuilder ParseUri(Uri uri)
    {
        if (uri.Scheme is not ("postgres" or "postgresql") || uri.Fragment.Length != 0 ||
            uri.AbsolutePath.Length <= 1 || uri.AbsolutePath[1..].Contains('/') || uri.Port == 0)
            throw new FormatException();

        var connection = new NpgsqlConnectionStringBuilder {
            Host = uri.IdnHost,
            Database = Uri.UnescapeDataString(uri.AbsolutePath[1..])
        };
        if (uri.Port > 0)
            connection.Port = uri.Port;
        if (uri.UserInfo.Length > 0)
        {
            var login = uri.UserInfo.Split(':', 2);
            connection.Username = Uri.UnescapeDataString(login[0]);
            if (login.Length == 2)
                connection.Password = Uri.UnescapeDataString(login[1]);
        }

        foreach (var option in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = option.Split('=', 2);
            if (pair.Length != 2 || !pair[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
                throw new FormatException();
            connection["SSL Mode"] = pair[1].Replace("-", "");
        }
        return connection;
    }
}
