using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

public sealed class BattleLogDeliveryTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private PooledDbContextFactory<GameDbContext> _factory = null!;
    private BattleLogRepository _reports = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _factory = new(new DbContextOptionsBuilder<GameDbContext>().UseSqlite(_connection).Options);
        _reports = new(_factory);
        await using var db = await _factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        db.Accounts.Add(new Account { Id = 1, AccountKey = "battle-log", Userid = "battle-log" });
        db.Roles.Add(new Role { Id = 1, AccountId = 1, Slot = 1 });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => _connection.DisposeAsync().AsTask();

    private static CSBattleLogReport Segment(uint id) => new() {
        BattleUid = 1, SegmentId = id, StartFrame = 1, EndFrame = 10
    };

    [Fact]
    public async Task SegmentsCanArriveOutOfOrder()
    {
        Assert.Equal(0, await _reports.AppendAsync(1, Segment(2)));
        Assert.Equal(0, await _reports.AppendAsync(1, Segment(1)));
        await using var db = await _factory.CreateDbContextAsync();
        Assert.Equal(2, await db.BattleLogSegments.CountAsync());
    }

    [Fact]
    public async Task ExactRetryIsAcknowledged()
    {
        var report = Segment(1);
        Assert.Equal(0, await _reports.AppendAsync(1, report));
        Assert.Equal((int)EnmTextCode.EnmTextBattleVerifySegmentDuplicate, await _reports.AppendAsync(1, report.Clone()));
    }

    [Fact]
    public async Task ConflictingRetryPreservesOriginal()
    {
        Assert.Equal(0, await _reports.AppendAsync(1, Segment(1)));
        var conflict = Segment(1);
        conflict.EndFrame++;
        Assert.Equal((int)EnmTextCode.EnmTextInvalidArgs, await _reports.AppendAsync(1, conflict));
        await using var db = await _factory.CreateDbContextAsync();
        Assert.Equal(10u, (await db.BattleLogSegments.SingleAsync()).EndFrame);
    }

    [Fact]
    public async Task FinalSegmentAllowsEarlierGaps()
    {
        var final = Segment(2);
        final.Events.Add(new PBBattleEvent { BattleEnd = new() });
        Assert.Equal(0, await _reports.AppendAsync(1, final));
        Assert.Equal(0, await _reports.AppendAsync(1, Segment(1)));
        Assert.Equal((int)EnmTextCode.EnmTextInvalidArgs, await _reports.AppendAsync(1, Segment(3)));
    }
}
