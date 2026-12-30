using System.Text.Json;
using Lunaria.SdkServer.Persistence;
using Lunaria.SdkServer.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class SdkHttpTests
{
    private const string PassportDevice = "native-passport-device";
    private const string RoleQueryPath = "/api/v3/passport/role/query";
    private const string AuthorizePath = "/api/v3/passport/authorize";

    /// <summary>ServerSelectionData:IsFirstLogin opens the server selection unless a role is on a listed world.</summary>
    [Fact]
    public async Task NativeRoleQueryReportsARoleOnTheListedWorld()
    {
        var login = await SignInAsync();
        var response = await SendV3Async(RoleQueryPath, new {
            login.ChannelToken,
            login.HeiToken,
            roleQueryScope = "AUTO_ASSOCIATED"
        });
        Assert.Equal(0, response.Code);
        using var payload = JsonDocument.Parse(response.Plaintext!);
        Assert.Single(payload.RootElement.EnumerateObject());
        var role = Assert.Single(payload.RootElement.GetProperty("list").EnumerateArray());
        Assert.Equal(login.ChannelUid, role.GetProperty("roleUid").GetString());
        Assert.False(role.TryGetProperty("level", out _));

        using var catalog = JsonDocument.Parse(await _http.GetStringAsync("/1.0/Release/query_client_url"));
        var worlds = catalog.RootElement.GetProperty("Data").GetProperty("urls").EnumerateObject()
            .SelectMany(region => region.Value.GetProperty("worlds").EnumerateArray())
            .Select(world => world.GetProperty("world").GetInt32().ToString()).Distinct();
        Assert.Equal(worlds, [role.GetProperty("serverId").GetString()]);
    }

    [Fact]
    public async Task NativeAuthorizeIssuesAScopedTicket()
    {
        var login = await SignInAsync();
        var response = await SendV3Async(AuthorizePath, new { login.ChannelToken, login.HeiToken, udid = PassportDevice });
        Assert.Equal(0, response.Code);
        using var payload = JsonDocument.Parse(response.Plaintext!);
        var ticket = payload.RootElement.GetProperty("ticket").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(ticket));
        Assert.NotEqual(login.HeiToken, ticket);
        var sessions = _app.Services.GetRequiredService<SessionStore>();
        Assert.Equal(login.ChannelUid, sessions.GetByPassportTicket(ticket, PassportDevice)!.ChannelUid);
        Assert.Null(sessions.GetByPassportTicket(ticket, "different-device"));
        _clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Null(sessions.GetByPassportTicket(ticket, PassportDevice));
        Assert.NotNull(sessions.Get(login.HeiToken));
    }

    [Theory]
    [InlineData(RoleQueryPath)]
    [InlineData(AuthorizePath)]
    public async Task PassportRejectsMixedSessionTokens(string path)
    {
        var first = await SignInAsync();
        var second = await SignInAsync();
        var response = await SendV3Async(path, new {
            first.HeiToken,
            second.ChannelToken,
            roleQueryScope = "AUTO_ASSOCIATED",
            udid = PassportDevice
        });
        Assert.NotEqual(0, response.Code);
        Assert.Null(response.Plaintext);
    }

    [Theory]
    [InlineData(RoleQueryPath)]
    [InlineData(AuthorizePath)]
    public async Task PassportRequiresSessionTokens(string path)
    {
        var response = await SendV3Async(path, new { roleQueryScope = "AUTO_ASSOCIATED", udid = PassportDevice });
        Assert.NotEqual(0, response.Code);
        Assert.Null(response.Plaintext);
    }

    [Fact]
    public async Task AuthorizingDoesNotInvalidateTheRoleQuery()
    {
        var login = await SignInAsync();
        var authorized = await SendV3Async(AuthorizePath, new { login.ChannelToken, login.HeiToken, udid = PassportDevice });
        Assert.Equal(0, authorized.Code);
        var roles = await SendV3Async(RoleQueryPath, new { login.ChannelToken, login.HeiToken, roleQueryScope = "AUTO_ASSOCIATED" });
        Assert.Equal(0, roles.Code);
    }

    [Theory]
    [InlineData(RoleQueryPath)]
    [InlineData(AuthorizePath)]
    public async Task PassportRejectsExpiredSessions(string path)
    {
        var login = await SignInAsync();
        _clock.Advance(TimeSpan.FromDays(31));
        var response = await SendV3Async(path, new {
            login.HeiToken,
            login.ChannelToken,
            roleQueryScope = "AUTO_ASSOCIATED",
            udid = PassportDevice
        });
        Assert.NotEqual(0, response.Code);
    }

    [Theory]
    [InlineData(RoleQueryPath)]
    [InlineData(AuthorizePath)]
    public async Task PassportRejectsLockedAccounts(string path)
    {
        var login = await SignInAsync();
        var factory = _app.Services.GetRequiredService<IDbContextFactory<SdkDbContext>>();
        await using var database = await factory.CreateDbContextAsync();
        var user = await database.Users.SingleAsync(row => row.Email == Email);
        user.Locked = true;
        await database.SaveChangesAsync();
        var response = await SendV3Async(path, new {
            login.HeiToken,
            login.ChannelToken,
            roleQueryScope = "AUTO_ASSOCIATED",
            udid = PassportDevice
        });
        Assert.NotEqual(0, response.Code);
    }

    [Fact]
    public async Task RoleQueryRejectsAnUnknownScope()
    {
        var login = await SignInAsync();
        var response = await SendV3Async(RoleQueryPath, new { login.ChannelToken, login.HeiToken, roleQueryScope = "unknown" });
        Assert.NotEqual(0, response.Code);
    }

    [Fact]
    public async Task AuthorizationRequiresADevice()
    {
        var login = await SignInAsync();
        var response = await SendV3Async(AuthorizePath, new { login.ChannelToken, login.HeiToken });
        Assert.NotEqual(0, response.Code);
    }
}
