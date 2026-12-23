using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Lunaria.SdkServer;
using Lunaria.SdkServer.Controllers;
using Lunaria.SdkServer.Persistence;
using Lunaria.SdkServer.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class SdkHttpTests : IAsyncLifetime
{
    private const string Email = "crypto-test@example.invalid";
    private const string Password = "local-test-password";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lunaria-sdk-http", Guid.NewGuid().ToString("N"));
    private WebApplication _app = null!;
    private HttpClient _http = null!;
    private SdkServerIdentity _identity = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        _identity = new SdkServerIdentity(Path.Combine(_directory, "identity.pem"));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _directory });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(_identity);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped(sp => new SdkCrypto(SdkV3Middleware.SessionFor(
            sp.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext!)));
        builder.Services.AddDbContextFactory<SdkDbContext>(options =>
            options.UseSqlite($"Data Source={Path.Combine(_directory, "users.db")};Pooling=False"));
        builder.Services.AddSingleton<UserRepository>();
        builder.Services.AddSingleton<SessionStore>();
        builder.Services.AddSingleton<TimeProvider>(_clock);
        builder.Services.AddSingleton<PasswordHasher>();
        builder.Services.AddSingleton<LastLoginTracker>();
        builder.Services.AddHttpClient();
        builder.Services.AddSingleton(new QueueState(10000, 5));
        builder.Services.AddSingleton<HotupdateStore>();
        builder.Services.Configure<SdkServerOptions>(_ => { });
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(AuthController).Assembly);
        builder.Services.AddRateLimiter(options => {
            options.AddPolicy("login", _ => RateLimitPartition.GetNoLimiter("login"));
            options.AddPolicy("risk", _ => RateLimitPartition.GetNoLimiter("risk"));
        });
        _app = builder.Build();
        _app.UseMiddleware<SdkV3Middleware>();
        _app.UseRateLimiter();
        _app.MapControllers();
        await using var database = await _app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>().CreateDbContextAsync();
        await database.Database.EnsureCreatedAsync();
        var hasher = _app.Services.GetRequiredService<PasswordHasher>();
        await _app.Services.GetRequiredService<UserRepository>().CreateAsync(Email, hasher.Hash(Password), null);
        await _app.StartAsync();
        _http = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    [Fact]
    public async Task V3EmailLoginReturnsEncryptedData()
    {
        var reply = await SendV3Async("/api/v3/safeLogin", Login(Password));
        Assert.Equal(0, reply.Code);
        using var login = JsonDocument.Parse(reply.Plaintext!);
        Assert.False(string.IsNullOrEmpty(login.RootElement.GetProperty("heiToken").GetString()));
        Assert.False(string.IsNullOrEmpty(login.RootElement.GetProperty("sdkUid").GetString()));
        AssertLoginFields(login.RootElement);
        Assert.Equal("email", login.RootElement.GetProperty("channelName").GetString());
        Assert.Equal(Email, login.RootElement.GetProperty("userAccountId").GetString());
        Assert.True(Guid.TryParseExact(login.RootElement.GetProperty("passportId").GetString(), "N", out _));
        Assert.True(login.RootElement.GetProperty("expireTime").GetInt64() > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        Assert.DoesNotContain(Password, reply.Plaintext!);
    }

    [Fact]
    public async Task V3RiskCheckUsesEncryptedRequest()
    {
        var loginReply = await SendV3Async("/api/v3/safeLogin", Login(Password));
        using var login = JsonDocument.Parse(loginReply.Plaintext!);
        var fields = login.RootElement;
        var reply = await SendV3Async("/api/v3/risk/checkAccount", Risk(
            fields.GetProperty("unionid").GetString()!,
            fields.GetProperty("passportId").GetString()!,
            fields.GetProperty("sdkUid").GetString()!));
        Assert.Equal(0, reply.Code);
        using var risk = JsonDocument.Parse(reply.Plaintext!);
        Assert.Equal(1, risk.RootElement.GetProperty("accountStatus").GetInt32());
        Assert.True(risk.RootElement.GetProperty("matching").GetBoolean());
        Assert.True(risk.RootElement.GetProperty("firstBinding").GetBoolean());
        Assert.Equal(JsonValueKind.String, risk.RootElement.GetProperty("area").ValueKind);
        Assert.Equal(JsonValueKind.String, risk.RootElement.GetProperty("whiteServerList").ValueKind);
    }

    [Theory]
    [InlineData("missing@example.invalid", false, 0)]
    [InlineData(Email, true, 100)]
    public async Task V3RiskRejectsUnavailableAccounts(string account, bool locked, int status)
    {
        if (locked)
        {
            var factory = _app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>();
            await using var database = await factory.CreateDbContextAsync();
            var user = await database.Users.SingleAsync(user => user.Email == Email);
            user.Locked = true;
            await database.SaveChangesAsync();
        }

        var reply = await SendV3Async("/api/v3/risk/checkAccount", Risk(account));
        using var risk = JsonDocument.Parse(reply.Plaintext!);
        Assert.Equal(0, reply.Code);
        Assert.Equal(status, risk.RootElement.GetProperty("accountStatus").GetInt32());
        Assert.False(risk.RootElement.GetProperty("matching").GetBoolean());
    }

    [Fact]
    public async Task V3WrongPasswordReturnsBusinessError()
    {
        var reply = await SendV3Async("/api/v3/safeLogin", Login("incorrect"));
        Assert.NotEqual(0, reply.Code);
        Assert.Null(reply.Plaintext);
    }

    [Fact]
    public async Task ParallelRequestsKeepTheirOwnKeys()
    {
        var requests = Enumerable.Range(0, 4).Select(_ => SendV3Async("/api/v3/risk/checkAccount", Risk(Email)));
        var replies = await Task.WhenAll(requests);
        foreach (var reply in replies)
        {
            Assert.Equal(0, reply.Code);
            using var risk = JsonDocument.Parse(reply.Plaintext!);
            Assert.True(risk.RootElement.GetProperty("matching").GetBoolean());
        }
    }

    [Fact]
    public async Task LegacyLoginStillReturnsCbcRet()
    {
        var crypto = new SdkCrypto();
        var encrypted = crypto.Encrypt(JsonSerializer.Serialize(Login(Password)));
        using var response = await _http.PostAsync("/api/safeLogin",
            new StringContent(JsonSerializer.Serialize(new { data = encrypted }), Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(0, document.RootElement.GetProperty("code").GetInt32());
        using var payload = JsonDocument.Parse(crypto.Decrypt(document.RootElement.GetProperty("ret").GetString()!));
        Assert.False(string.IsNullOrEmpty(payload.RootElement.GetProperty("heiToken").GetString()));
    }

    private async Task<SdkReply> SendV3Async(string path, object payload)
    {
        using var client = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var serverPublic = ECDiffieHellman.Create();
        serverPublic.ImportSubjectPublicKeyInfo(Convert.FromBase64String(_identity.PublicKey), out _);
        using var cipher = new SdkV3Session(client.DeriveKeyFromHash(serverPublic.PublicKey, HashAlgorithmName.SHA256));
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Lys-Client-Pub", Convert.ToBase64String(client.ExportSubjectPublicKeyInfo()));
        request.Headers.Add("Lys-Service", "app");
        request.Headers.Add("lys-request-base64encoded", "true");
        request.Content = new StringContent(cipher.Encrypt(JsonSerializer.Serialize(payload)), Encoding.UTF8, "application/json");
        using var response = await _http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(document.RootElement.TryGetProperty("ret", out _));
        var data = document.RootElement.GetProperty("data");
        return new SdkReply(document.RootElement.GetProperty("code").GetInt32(),
            data.ValueKind == JsonValueKind.String ? cipher.Decrypt(data.GetString()!) : null);
    }

    private static object Login(string password) => new {
        platform = "pc",
        channelName = "email",
        subChannelName = "onekey",
        appId = "local-test-app",
        serverNode = "CN",
        udid = "local-test-device",
        channelUid = "",
        channelToken = "",
        deviceModel = "local-test-pc",
        deviceBrand = "Windows",
        extraParams = JsonSerializer.Serialize(new { account = Email, password }),
        account = Email
    };

    private static object Risk(string account, string passportId = "", string sdkUid = "") => new {
        appId = "local-test-app",
        serverNode = "CN",
        account,
        udid = "local-test-device",
        channelName = "email",
        passportId,
        sdkUid,
        deviceType = "windows",
        platform = "pc",
        deviceBoardUuid = "local-test-board"
    };

    private static void AssertLoginFields(JsonElement login)
    {
        // FHeSDKLoginModel property descriptors in the inspected 1.0 client.
        string[] strings = [
            "channelToken", "channelUid", "heiToken", "sdkUid", "unionid", "nickname", "headImgurl",
            "channelName", "userAccountId", "userLoginTime", "extraParams", "subChannelName", "type",
            "area", "serverId", "whiteServerList", "passportId"
        ];
        foreach (var field in strings)
            Assert.Equal(JsonValueKind.String, login.GetProperty(field).ValueKind);

        Assert.Equal(JsonValueKind.Number, login.GetProperty("expireTime").ValueKind);
        Assert.Equal(JsonValueKind.Number, login.GetProperty("status").ValueKind);
        Assert.Equal(JsonValueKind.Number, login.GetProperty("identityType").ValueKind);
        Assert.IsType<bool>(login.GetProperty("cacheHistory").GetBoolean());
        Assert.IsType<bool>(login.GetProperty("firstLoginToApp").GetBoolean());
        Assert.Equal(JsonValueKind.Array, login.GetProperty("roleInfoList").ValueKind);
        Assert.Equal(23, login.EnumerateObject().Count());
    }

    public async Task DisposeAsync()
    {
        _http?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
        _identity?.Dispose();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    private sealed record SdkReply(int Code, string? Plaintext);
}
