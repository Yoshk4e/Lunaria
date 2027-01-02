using System.Text.Json;
using System.Threading.Channels;
using Lunaria.SdkServer.Persistence;
using Lunaria.SdkServer.Services;
using Lunaria.SdkServer.Wire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class SdkHttpTests
{
    private readonly SdkClock _clock = new();

    [Fact]
    public async Task HistoricalLoginUsesCachedChannelToken()
    {
        var original = await SignInAsync();
        var reply = await SendV3Async("/api/v3/historicalSafeLogin", Historical(original));
        Assert.Equal(0, reply.Code);
        using var response = JsonDocument.Parse(reply.Plaintext!);
        AssertLoginFields(response.RootElement);
        var renewed = JsonSerializer.Deserialize<LoginData>(reply.Plaintext!)!;
        Assert.True(renewed.CacheHistory);
        Assert.Equal(original.ChannelUid, renewed.ChannelUid);
        Assert.Equal(original.PassportId, renewed.PassportId);
        Assert.NotEqual(original.HeiToken, renewed.HeiToken);
    }

    [Fact]
    public async Task CachedLoginStillWorksAfterTheServerRestarts()
    {
        var login = await SignInAsync();
        var factory = _app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>();

        var restarted = new SessionStore(factory, _clock);
        Assert.Null(restarted.GetByChannelToken(login.ChannelToken));
        Assert.Equal(1, await restarted.LoadAsync());
        var entry = restarted.GetByChannelToken(login.ChannelToken)!;
        Assert.Same(entry, restarted.Get(login.HeiToken));
        Assert.Same(entry, restarted.GetBySdkUid(login.SdkUid));
        Assert.Equal(_app.Services.GetRequiredService<SessionStore>().Get(login.HeiToken), entry);

        _clock.Advance(TimeSpan.FromDays(7));
        Assert.Equal(0, restarted.RemoveExpired());
        Assert.Same(entry, restarted.GetByChannelToken(login.ChannelToken));
        _clock.Advance(TimeSpan.FromDays(24));
        Assert.Equal(1, restarted.RemoveExpired());
        await using var database = await factory.CreateDbContextAsync();
        Assert.Empty(database.Sessions);
    }

    [Fact]
    public async Task CleanupKeepsASessionRenewedWhileItRuns()
    {
        var database = new HookedFactory(_app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>());
        var sessions = new SessionStore(database, _clock);
        var renewed = sessions.CreateSession(Guid.NewGuid(), "renewed@example.com", 60, "email", "email");
        var expired = sessions.CreateSession(Guid.NewGuid(), "expired@example.com", 60, "email", "email");
        _clock.Advance(TimeSpan.FromSeconds(61));
        // Cleanup has already picked both sessions when it opens the database.
        database.BeforeCreate = () => sessions.Renew(renewed, 3600);

        Assert.Equal(1, sessions.RemoveExpired());

        Assert.NotNull(sessions.Get(renewed.HeiToken));
        Assert.NotNull(sessions.GetByChannelToken(renewed.ChannelToken));
        Assert.NotNull(sessions.GetBySdkUid(renewed.SdkUid));
        Assert.Null(sessions.Get(expired.HeiToken));
        var restarted = new SessionStore(database, _clock);
        Assert.Equal(1, await restarted.LoadAsync());
        Assert.NotNull(restarted.Get(renewed.HeiToken));
    }

    [Fact]
    public async Task ASessionRenewedRightAfterCleanupIsSavedAgain()
    {
        var factory = _app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>();
        var sessions = new SessionStore(factory, _clock);
        var entry = sessions.CreateSession(Guid.NewGuid(), "renewed@example.com", 60, "email", "email");
        _clock.Advance(TimeSpan.FromSeconds(61));
        Assert.Equal(1, sessions.RemoveExpired());

        sessions.Renew(entry, 3600);

        var restarted = new SessionStore(factory, _clock);
        Assert.Equal(1, await restarted.LoadAsync());
        Assert.NotNull(restarted.Get(entry.HeiToken));
    }

    [Fact]
    public async Task CleanupTriesAgainAfterTheDatabaseFails()
    {
        var database = new HookedFactory(_app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>());
        var sessions = new SessionStore(database, _clock);
        sessions.CreateSession(Guid.NewGuid(), "expired@example.com", 60, "email", "email");
        _clock.Advance(TimeSpan.FromSeconds(61));
        var ticks = new ManualTimer();
        var log = new CleanupLog();
        using var cleanup = new SessionCleanupService(sessions, log, ticks);
        await cleanup.StartAsync(CancellationToken.None);
        database.BeforeCreate = () => throw new InvalidOperationException("database is locked");

        await ticks.FireAsync();
        Assert.Equal(LogLevel.Warning, await log.NextAsync());
        Assert.False(cleanup.ExecuteTask!.IsCompleted);
        await ticks.FireAsync();
        Assert.Equal(LogLevel.Debug, await log.NextAsync());

        await using (var saved = database.CreateDbContext()) Assert.Empty(saved.Sessions);
        await cleanup.StopAsync(CancellationToken.None);
        Assert.True(cleanup.ExecuteTask!.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task SessionsAreSavedInADatabaseMadeBeforeTheyWere()
    {
        var factory = _app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>();
        await using (var database = await factory.CreateDbContextAsync())
        {
            await database.Database.ExecuteSqlRawAsync("DROP TABLE sessions");
            await database.Database.MigrateAsync();
        }

        var sessions = _app.Services.GetRequiredService<SessionStore>();
        Assert.Equal(0, await sessions.LoadAsync());
        var login = await SignInAsync();
        Assert.Equal(1, await new SessionStore(factory, _clock).LoadAsync());
        var reply = await SendV3Async("/api/v3/historicalSafeLogin", Historical(login));
        Assert.Equal(0, reply.Code);
    }

    [Theory]
    [InlineData("channelToken")]
    [InlineData("channelUid")]
    [InlineData("channelName")]
    public async Task HistoricalLoginRejectsChangedCredentials(string field)
    {
        var login = await SignInAsync();
        var request = JsonSerializer.Deserialize<Dictionary<string, string>>(JsonSerializer.Serialize(Historical(login)))!;
        request[field] = "invalid";
        var reply = await SendV3Async("/api/v3/historicalSafeLogin", request);
        Assert.Equal(SdkErrorCodes.InvalidCredentials, reply.Code);
        Assert.Null(reply.Plaintext);
    }

    [Fact]
    public async Task FetchCurrentTokenPreservesActiveSession()
    {
        var login = await SignInAsync();
        var reply = await SendV3Async("/api/v3/fetchCurrentToken", CurrentToken(login));
        Assert.Equal(0, reply.Code);
        var current = JsonSerializer.Deserialize<LoginData>(reply.Plaintext!)!;
        Assert.Equal(login.HeiToken, current.HeiToken);
        Assert.Equal(login.ChannelToken, current.ChannelToken);
        Assert.Equal(login.ExpireTime, current.ExpireTime);
    }

    [Fact]
    public async Task StartingTheClientKeepsTheLoginFromExpiring()
    {
        var login = await SignInAsync();
        var sessions = _app.Services.GetRequiredService<SessionStore>();
        var ticket = sessions.AuthorizePassport(sessions.Get(login.HeiToken)!, "local-test-device")!;
        var expiry = login.ExpireTime;
        for (var start = 0; start < 3; start++)
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            var reply = await SendV3Async("/api/v3/fetchCurrentToken", CurrentToken(login));
            Assert.Equal(0, reply.Code);
            var current = JsonSerializer.Deserialize<LoginData>(reply.Plaintext!)!;
            Assert.True(current.ExpireTime > expiry);
            if (start == 0) Assert.NotNull(sessions.GetByPassportTicket(ticket, "local-test-device"));
            expiry = current.ExpireTime;
            _clock.Advance(TimeSpan.FromDays(20));
        }

        var restarted = new SessionStore(_app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>(), _clock);
        Assert.Equal(1, await restarted.LoadAsync());
        Assert.Equal(sessions.Get(login.HeiToken), restarted.Get(login.HeiToken));
    }

    [Fact]
    public async Task FetchRejectsTokensFromDifferentSessions()
    {
        var first = await SignInAsync();
        var second = await SignInAsync();
        var reply = await SendV3Async("/api/v3/fetchCurrentToken", CurrentToken(first with {
            ChannelToken = second.ChannelToken
        }));
        Assert.Equal(SdkErrorCodes.InvalidCredentials, reply.Code);
        Assert.Null(reply.Plaintext);
    }

    [Theory]
    [InlineData("/api/v3/historicalSafeLogin")]
    [InlineData("/api/v3/fetchCurrentToken")]
    [InlineData("/api/v3/risk/bindDevice")]
    public async Task LoginContinuationRejectsExpiredSessions(string route)
    {
        var login = await SignInAsync();
        _clock.Advance(TimeSpan.FromDays(31));
        var request = route switch {
            "/api/v3/historicalSafeLogin" => Historical(login),
            "/api/v3/fetchCurrentToken" => CurrentToken(login),
            _ => Device(login)
        };
        var reply = await SendV3Async(route, request);
        Assert.Equal(SdkErrorCodes.InvalidCredentials, reply.Code);
        Assert.Null(reply.Plaintext);
    }

    [Theory]
    [InlineData("/api/v3/historicalSafeLogin")]
    [InlineData("/api/v3/fetchCurrentToken")]
    public async Task CachedLoginRejectsAnAccountLockedLater(string route)
    {
        var login = await SignInAsync();
        var factory = _app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>();
        await using var database = await factory.CreateDbContextAsync();
        var user = await database.Users.SingleAsync(user => user.Email == Email);
        user.Locked = true;
        await database.SaveChangesAsync();
        var request = route.EndsWith("historicalSafeLogin", StringComparison.Ordinal) ? Historical(login) : CurrentToken(login);
        var reply = await SendV3Async(route, request);
        Assert.Equal(SdkErrorCodes.InvalidCredentials, reply.Code);
    }

    [Fact]
    public async Task DeviceBindingCompletesTheRiskFlow()
    {
        var login = await SignInAsync();
        var risk = Risk(login.Unionid, login.PassportId, login.SdkUid);
        var before = await SendV3Async("/api/v3/risk/checkAccount", risk);
        using var first = JsonDocument.Parse(before.Plaintext!);
        Assert.True(first.RootElement.GetProperty("firstBinding").GetBoolean());

        var bound = await SendV3Async("/api/v3/risk/bindDevice", Device(login));
        Assert.Equal(0, bound.Code);
        Assert.Equal("{}", bound.Plaintext);

        var after = await SendV3Async("/api/v3/risk/checkAccount", risk);
        using var next = JsonDocument.Parse(after.Plaintext!);
        Assert.Equal(1, next.RootElement.GetProperty("accountStatus").GetInt32());
        Assert.False(next.RootElement.GetProperty("firstBinding").GetBoolean());

        var renewed = await SendV3Async("/api/v3/historicalSafeLogin", Historical(login));
        var cached = JsonSerializer.Deserialize<LoginData>(renewed.Plaintext!)!;
        var repeat = await SendV3Async("/api/v3/risk/checkAccount", Risk(cached.Unionid, cached.PassportId, cached.SdkUid));
        using var repeated = JsonDocument.Parse(repeat.Plaintext!);
        Assert.False(repeated.RootElement.GetProperty("firstBinding").GetBoolean());
    }

    [Fact]
    public async Task DeviceBindingRejectsMismatchedAccountIds()
    {
        var login = await SignInAsync();
        var reply = await SendV3Async("/api/v3/risk/bindDevice", Device(login with { PassportId = "another-account" }));
        Assert.Equal(SdkErrorCodes.InvalidCredentials, reply.Code);
        var risk = await SendV3Async("/api/v3/risk/checkAccount", Risk(login.Unionid, login.PassportId, login.SdkUid));
        using var result = JsonDocument.Parse(risk.Plaintext!);
        Assert.True(result.RootElement.GetProperty("firstBinding").GetBoolean());
    }

    private async Task<LoginData> SignInAsync()
    {
        var reply = await SendV3Async("/api/v3/safeLogin", Login(Password));
        Assert.Equal(0, reply.Code);
        return JsonSerializer.Deserialize<LoginData>(reply.Plaintext!)!;
    }

    private static object Historical(LoginData login) => new {
        platform = "pc",
        appId = "local-test-app",
        serverNode = "CN",
        channelName = login.ChannelName,
        subChannelName = login.SubChannelName,
        channelUid = login.ChannelUid,
        channelToken = login.ChannelToken,
        udid = "local-test-device",
        deviceModel = "local-test-pc",
        deviceBrand = "Windows"
    };

    private static object CurrentToken(LoginData login) => new {
        platform = "pc",
        appId = "local-test-app",
        serverNode = "CN",
        channelName = login.ChannelName,
        subChannelName = login.SubChannelName,
        heiToken = login.HeiToken,
        channelToken = login.ChannelToken,
        udid = "local-test-device",
        avatarPermission = "false"
    };

    private static object Device(LoginData login) => new {
        appId = "local-test-app",
        serverNode = "CN",
        account = login.Unionid,
        udid = "local-test-device",
        deviceBoardUuid = "local-test-board",
        deviceType = "windows",
        channelName = login.ChannelName,
        subChannelName = login.SubChannelName,
        channelUid = login.ChannelUid,
        sdkUid = login.SdkUid,
        passportId = login.PassportId,
        platform = "pc",
        version = "local-test",
        versionCode = "1",
        gameHotfixVersion = "1",
        extra = "{}"
    };

    /// <summary>Runs an action once, right before the next database context is created.</summary>
    private sealed class HookedFactory(IDbContextFactory<SdkDbContext> inner) : IDbContextFactory<SdkDbContext>
    {
        public Action? BeforeCreate { get; set; }

        public SdkDbContext CreateDbContext()
        {
            var action = BeforeCreate;
            BeforeCreate = null;
            action?.Invoke();
            return inner.CreateDbContext();
        }
    }

    private sealed class ManualTimer : TimeProvider
    {
        private readonly TaskCompletionSource<Action> _created = new();
        public async Task FireAsync() => (await _created.Task.WaitAsync(TimeSpan.FromSeconds(10)))();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _created.SetResult(() => callback(state));
            return new Handle();
        }

        private sealed class Handle : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class CleanupLog : ILogger<SessionCleanupService>
    {
        private readonly Channel<LogLevel> _levels = Channel.CreateUnbounded<LogLevel>();
        public Task<LogLevel> NextAsync() => _levels.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (eventId.Id == 0) _levels.Writer.TryWrite(logLevel);
        }
    }

    private sealed class SdkClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now += duration;
    }
}
