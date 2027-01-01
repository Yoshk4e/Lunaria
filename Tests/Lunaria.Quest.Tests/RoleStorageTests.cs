using Lunaria.Database;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.GameServer;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class RoleStorageTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void ClientRecordsOwnTheirInputs()
    {
        var player = new Player(1, fixture.Data);
        var favorites = new List<uint>();
        var masks = new List<uint>();
        player.LoadClientRecords(favorites, masks);
        player.ClearDirty();
        favorites.Add(1);
        masks.Add(1);
        Assert.Empty(player.FavoriteGameplayIds);
        Assert.Empty(player.RevealedTextMaskIds);
        Assert.False(player.IsDirty);
    }

    [Fact]
    public async Task StaleSessionCannotOverwriteCommittedWallet()
    {
        var postgres = Environment.GetEnvironmentVariable("LUNARIA_TEST_POSTGRES");
        await using var sqlite = new SqliteConnection("Data Source=:memory:");
        var options = new DbContextOptionsBuilder<GameDbContext>();
        if (postgres is null)
        {
            await sqlite.OpenAsync();
            options.UseSqlite(sqlite);
        } else
        {
            var database = new DatabaseOptions { Provider = "PostgreSQL", PostgresUrl = postgres };
            database.Configure(options, Environment.CurrentDirectory, typeof(GameServerOptions).Assembly.GetName().Name);
        }

        var factory = new PooledDbContextFactory<GameDbContext>(options.Options);
        await using var db = factory.CreateDbContext();
        if (db.Database.IsNpgsql())
            await db.InitializeDatabaseAsync();
        else
            await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        await VerifyStaleSession(factory);
    }

    private async Task VerifyStaleSession(IDbContextFactory<GameDbContext> factory)
    {
        var session = await CreateSession(factory);
        var store = CreateStore(factory);
        var id = session.Roles.All[0].Id;
        var now = DateTimeOffset.UtcNow;
        var first = await store.LoadAsync(session, id, now);
        await store.SaveAsync(first);
        var stale = await store.LoadAsync(session, id, now);
        var original = first.Wallet.Coin;
        first.Wallet.Credit(first.Wallet.CoinMoneyType, 5);
        stale.Wallet.Credit(stale.Wallet.CoinMoneyType, 13);
        await store.SaveAsync(first);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => store.SaveAsync(stale));
        Assert.True(stale.IsDirty);
        Assert.Equal(original + 5, (await store.LoadAsync(session, id, now)).Wallet.Coin);
    }

    private async Task<Player> CreateSession(IDbContextFactory<GameDbContext> factory)
    {
        var key = Guid.NewGuid().ToString("N");
        var account = await new AccountRepository(factory).UpsertOnLoginAsync(key, "test", key, "");
        var roles = new RoleRepository(factory, NullLogger<RoleRepository>.Instance);
        var first = await roles.CreateAsync(account.Id, 0, "", "");
        var second = await roles.CreateAsync(account.Id, 1, "", "");
        var now = DateTimeOffset.UtcNow;
        var name = "Test" + key[..8];
        var duplicate = await Assert.ThrowsAsync<RoleRepositoryException>(() => roles.CreateAsync(account.Id, 0, "", ""));
        Assert.Equal(RoleRepositoryError.CapReached, duplicate.Error);
        var named = await Task.WhenAll(
            roles.InitializeNamingAsync(account.Id,
                RoleState.FromRow(first) with { Name = name, Gender = (int)Msg.EnmGender.Female }, now),
            roles.InitializeNamingAsync(account.Id,
                RoleState.FromRow(second) with { Name = name.ToLowerInvariant(), Gender = (int)Msg.EnmGender.Male }, now));
        Assert.NotEqual(named[0].NameCode, named[1].NameCode);
        var session = new Player(1, fixture.Data);
        session.Account.Bind(account.Id, key, key, now);
        session.Roles.Load(named);
        return session;
    }

    private static RoleStateStore CreateStore(IDbContextFactory<GameDbContext> factory) => new(factory,
        new RoleRepository(factory, NullLogger<RoleRepository>.Instance),
        new CharacterRepository(factory, NullLogger<CharacterRepository>.Instance),
        new MotiveRepository(factory, NullLogger<MotiveRepository>.Instance),
        new GuideRepository(factory, NullLogger<GuideRepository>.Instance),
        new MailRepository(factory, NullLogger<MailRepository>.Instance),
        new RoleSaveRepository(factory, NullLogger<RoleSaveRepository>.Instance));
}
