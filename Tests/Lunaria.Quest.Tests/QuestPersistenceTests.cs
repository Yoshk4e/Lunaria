using System.Text.Json;
using System.Text.Json.Nodes;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Player.Persistence.Saves;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class QuestPersistenceTests(QuestGameplayFixture fixture)
{
    [Fact]
    public async Task Version32DatabaseSaveIsRepairedAndQuestStateSurvivesReconnect()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<GameDbContext>().UseSqlite(connection).Options;
        var factory = new PooledDbContextFactory<GameDbContext>(options);
        var repository = new RoleSaveRepository(factory, NullLogger<RoleSaveRepository>.Instance);
        var initial = new Player(1, fixture.Data);
        initial.Tasks.StartTask(1, 11002);
        var old = JsonNode.Parse(JsonSerializer.Serialize(RoleSaveMapper.Capture(initial)))!;
        old["schema_version"] = 32;
        foreach (var task in old["quests"]!["processing"]!.AsArray()) task!.AsObject().Remove("is_activated");
        await using (var db = await factory.CreateDbContextAsync())
        {
            await db.Database.EnsureCreatedAsync();
            db.Accounts.Add(new Account { Id = 1, AccountKey = "quest-test", Userid = "quest-test" });
            db.Roles.Add(new Role { Id = 1, AccountId = 1, Slot = 1 });
            db.RoleSaves.Add(new RoleSave { RoleId = 1, State = old.ToJsonString() });
            await db.SaveChangesAsync();
        }
        var loaded = new Player(1, fixture.Data);
        Assert.True(await repository.LoadIntoAsync(1, loaded));
        Assert.True(loaded.Tasks.IsActivated(1, 11002));
        Assert.Equal(0, loaded.Tasks.SetActivation(1, 11002, false));
        Assert.Equal(0, loaded.Tasks.UpdateVariable(1, 11002, 10010, long.MinValue, true));
        Assert.Equal(0, loaded.Tasks.UpdateVariable(1, 11002, 10010, long.MaxValue, false));
        loaded.Map.PrepareQuestSpawn(Lunaria.Game.Resources.TaskSpawnPoint.Parse(fixture.Data.Tasks.Action(1, 9100100900)!));
        loaded.LockPicking.Successful(20002);
        loaded.Collections.LoadCollectedInstances([111661]);
        await repository.SaveAsync(1, loaded);
        var restored = new Player(1, fixture.Data);
        Assert.True(await repository.LoadIntoAsync(1, restored));
        Assert.False(restored.Tasks.IsActivated(1, 11002));
        Assert.Equal(long.MinValue, restored.Tasks.TaskDataOf(1, 11002)!.LocalVariables.Single().Value);
        Assert.Contains(20002u, restored.LockPicking.Save.CompletedLocks);
        Assert.Contains(111661u, restored.Collections.CollectedInstances);
        Assert.Equal(9100100900ul, restored.Map.PreparedSpawn!.ActionId);
        await using var verify = await factory.CreateDbContextAsync();
        Assert.Equal(RoleSaveMigrations.CurrentVersion, JsonNode.Parse((await verify.RoleSaves.SingleAsync()).State)!["schema_version"]!.GetValue<int>());
        Assert.Equal(RoleSaveMigrations.CurrentVersion.ToString(), (await verify.RoleSaveSections.SingleAsync(row => row.Name == "schema_version")).State);
    }

    [Theory]
    [InlineData(11002009ul)]
    [InlineData(11002027ul)]
    public void CompletedStoryVisitRecoversFromNativeReturnBoundary(ulong step)
    {
        var player = new Player(1, fixture.Data);
        player.Map.Load(212001001001, fixture.Data.Starter.Savepoint, [], [], (0, 0, 0));
        player.Tasks.Load([(1u, 11002u, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], [(1u, 91001u)]);
        player.RestoreCompletedStoryReturn();
        Assert.Equal(100001001001ul, player.Map.MapId);
        Assert.Equal((150193, 50491, 32118), player.Map.Position);
        Assert.Equal(-118, player.Map.SpawnRotation().Y);
    }
}
