using Google.Protobuf;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.GameServer.Handlers.Recv;
using Lunaria.GameServer.Net;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class RoleRenameTests(QuestGameplayFixture fixture)
{
    [Fact]
    public async Task RenamesPersistWithIndependentCooldowns()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<GameDbContext>().UseSqlite(connection).Options;
        var factory = new PooledDbContextFactory<GameDbContext>(options);
        var repo = new RoleRepository(factory, NullLogger<RoleRepository>.Instance);
        var handler = new HandleRenameRole(repo, NullLogger<HandleRenameRole>.Instance);
        await using (var db = await factory.CreateDbContextAsync())
        {
            await db.Database.EnsureCreatedAsync();
            db.Accounts.Add(new Account { Id = 1, AccountKey = "rename-test", Userid = "rename-test" });
            db.Roles.AddRange(
                new Role { Id = 1, AccountId = 1, Slot = 0, Name = "Alice", SecondName = "Bob", NameCode = 3, Initialized = true },
                new Role { Id = 2, AccountId = 1, Slot = 1, Name = "Charlie", SecondName = "Drew", NameCode = 7, Initialized = true });
            await db.SaveChangesAsync();
        }

        var clock = new RenameClock();
        var initial = clock.Now;
        var ctx = await ConnectAsync();
        var sameName = await handler.OnRenameRole(ctx, new CSRenameRole { NewName = ByteString.CopyFromUtf8("Alice") });
        Assert.Equal((int)EnmTextCode.EnmTextRenameSameAsCurrent, sameName.Result);
        var otherName = await handler.OnRenameSecondRole(ctx, new CSRenameSecondRole { NewName = ByteString.CopyFromUtf8("Alice") });
        Assert.Equal((int)EnmTextCode.EnmTextRoleNameSame, otherName.Result);
        var malformed = await handler.OnRenameRole(ctx, new CSRenameRole { NewName = ByteString.CopyFrom(new byte[] { 0xff }) });
        Assert.Equal((int)EnmTextCode.EnmTextIllegalRoleName, malformed.Result);

        var protagonist = await handler.OnRenameRole(ctx, new CSRenameRole { NewName = ByteString.CopyFromUtf8("Charlie") });
        Assert.Equal(0, protagonist.Result);
        Assert.Equal(8, protagonist.NameCode);
        Assert.Equal("Charlie", protagonist.NewName.ToStringUtf8());
        Assert.Equal(initial.AddHours(72).ToUnixTimeSeconds(), protagonist.NextRenameTime);
        Assert.Equal("Charlie", ctx.Player.Roles.Active()!.Name);
        Assert.Equal(0, ctx.Player.Roles.Active()!.NextSecondRenameTime);

        clock.Now = initial.AddHours(1);
        var twin = await handler.OnRenameSecondRole(ctx, new CSRenameSecondRole { NewName = ByteString.CopyFromUtf8("Eve") });
        Assert.Equal(0, twin.Result);
        Assert.Equal("Eve", twin.NewName.ToStringUtf8());
        Assert.Equal(initial.AddHours(73).ToUnixTimeSeconds(), twin.NextSecondRenameTime);
        Assert.Equal("Eve", ctx.Player.Roles.Active()!.SecondName);

        ctx = await ConnectAsync();
        var reloaded = ctx.Player.Roles.Active()!;
        Assert.Equal(("Charlie", "Eve", 8, protagonist.NextRenameTime, twin.NextSecondRenameTime),
            (reloaded.Name, reloaded.SecondName, reloaded.NameCode, reloaded.NextRenameTime, reloaded.NextSecondRenameTime));
        var mainRequest = new CSRenameRole { NewName = ByteString.CopyFromUtf8("Faye") };
        var mainBlocked = await handler.OnRenameRole(ctx, mainRequest);
        Assert.Equal(((int)EnmTextCode.EnmTextRenameInCooldown, 0, protagonist.NextRenameTime),
            (mainBlocked.Result, mainBlocked.NameCode, mainBlocked.NextRenameTime));

        clock.Now = initial.AddHours(72);
        Assert.Equal(0, (await handler.OnRenameRole(ctx, mainRequest)).Result);
        var twinBlocked = await handler.OnRenameSecondRole(ctx, new CSRenameSecondRole { NewName = ByteString.CopyFromUtf8("Gale") });
        Assert.Equal(((int)EnmTextCode.EnmTextRenameInCooldown, twin.NextSecondRenameTime),
            (twinBlocked.Result, twinBlocked.NextSecondRenameTime));

        async Task<NetContext> ConnectAsync()
        {
            var player = new Player(1, fixture.Data, clock);
            player.Account.Bind(1, "rename-test", "rename-test", clock.Now);
            player.Roles.Load(await repo.ListByAccountAsync(1));
            Assert.True(player.Roles.SetActive(1));
            return new NetContext(player, null!, null!, null!, fixture.Data, null!);
        }
    }

    private sealed class RenameClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
