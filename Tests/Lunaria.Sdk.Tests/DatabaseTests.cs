using Lunaria.Database;
using Lunaria.SdkServer.Persistence;
using Lunaria.SdkServer.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;
using Xunit;

namespace Lunaria.Sdk.Tests;

public sealed class DatabaseTests
{
    [Fact]
    public void PostgresUriPreservesEscapedValues()
    {
        var settings = new DatabaseOptions {
            Provider = "PostgreSQL",
            PostgresUrl = "postgres://user%40host:a%3Ab%3Bc@localhost:6543/my%20db?sslmode=verify-full",
            MaxConnections = 9,
            ConnectTimeoutSeconds = 11
        };
        var builder = new DbContextOptionsBuilder<SdkDbContext>();
        settings.Configure(builder, Environment.CurrentDirectory);
        using var db = new SdkDbContext(builder.Options);
        var parsed = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        Assert.Equal("user@host", parsed.Username);
        Assert.Equal("a:b;c", parsed.Password);
        Assert.Equal("my db", parsed.Database);
        Assert.Equal(6543, parsed.Port);
        Assert.Equal(9, parsed.MaxPoolSize);
        Assert.Equal(11, parsed.Timeout);
        Assert.Equal(SslMode.VerifyFull, parsed.SslMode);
    }

    [Theory]
    [InlineData("Sqlite", "postgres://user:secret@localhost/db")]
    [InlineData("PostgreSQL", "postgres://user:secret@localhost/")]
    [InlineData("PostgreSQL", "Host=localhost;Password=secret;BadKeyword=x")]
    [InlineData("PostgreSQL", "")]
    [InlineData("", "")]
    public void InvalidConfigurationFailsClosed(string provider, string url)
    {
        var settings = new DatabaseOptions { Provider = provider, PostgresUrl = url };
        var error = Assert.Throws<InvalidOperationException>(() =>
            settings.Configure(new DbContextOptionsBuilder<SdkDbContext>(), Environment.CurrentDirectory));
        Assert.DoesNotContain("secret", error.ToString());
    }

    [Fact]
    public async Task UnreachablePostgresNeverCreatesSqlite()
    {
        using var reserved = new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream,
            System.Net.Sockets.ProtocolType.Tcp);
        reserved.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        var port = ((System.Net.IPEndPoint)reserved.LocalEndPoint!).Port;
        var settings = new DatabaseOptions {
            Provider = "PostgreSQL",
            PostgresUrl = $"Host=127.0.0.1;Port={port};Database=unreachable;Username=test",
            ConnectTimeoutSeconds = 1,
            SqlitePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db")
        };
        var builder = new DbContextOptionsBuilder<SdkDbContext>();
        settings.Configure(builder, Environment.CurrentDirectory);
        await using var db = new SdkDbContext(builder.Options);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => db.InitializeDatabaseAsync());
        Assert.IsAssignableFrom<NpgsqlException>(failure.InnerException);
        Assert.False(File.Exists(settings.SqlitePath));
    }

    [Fact]
    public async Task AccountsAndSessionsSurviveRestart()
    {
        var postgres = Environment.GetEnvironmentVariable("LUNARIA_TEST_POSTGRES");
        var file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        var settings = new DatabaseOptions {
            Provider = postgres is null ? "Sqlite" : "PostgreSQL",
            SqlitePath = file,
            PostgresUrl = postgres
        };
        var builder = new DbContextOptionsBuilder<SdkDbContext>();
        settings.Configure(builder, Environment.CurrentDirectory);
        var factory = new PooledDbContextFactory<SdkDbContext>(builder.Options);
        try
        {
            await using (var db = factory.CreateDbContext())
                await db.InitializeDatabaseAsync();
            var accounts = new UserRepository(factory);
            var email = $"{Guid.NewGuid():N}@example.org";
            var user = await accounts.CreateAsync(email, "test", null);
            var session = new SessionStore(factory).CreateSession(user.Id, email, 3600, "test", "test");
            await using (var db = factory.CreateDbContext())
                await db.InitializeDatabaseAsync();
            var restored = new SessionStore(factory);
            await restored.LoadAsync();
            Assert.Equal(user.Id, restored.Get(session.HeiToken)?.UserId);
            Assert.Equal(user.Id, (await accounts.FindByEmailAsync(email))?.Id);
        }
        finally
        {
            if (postgres is null)
            {
                using var db = factory.CreateDbContext();
                Microsoft.Data.Sqlite.SqliteConnection.ClearPool((Microsoft.Data.Sqlite.SqliteConnection)db.Database.GetDbConnection());
                File.Delete(file);
            }
        }
    }
}
