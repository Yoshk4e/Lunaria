using System.Globalization;
using Lunaria.SdkServer.Services;
using Lunaria.SdkServer.Wire;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Lunaria.SdkServer.Controllers;

public sealed partial class AuthController
{
    private const string AssociatedRoleScope = "AUTO_ASSOCIATED";

    [HttpPost("/api/v3/passport/role/query")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> QueryPassportRoles()
    {
        var parse = await ParseEnvelope<PassportRequest>(await ReadBodyAsync()).ConfigureAwait(false);
        if (parse.Error is { } error) return AuthFailure(SdkErrorCodes.InvalidExtraParams, error);
        var request = parse.Value!;
        if (request.RoleQueryScope != AssociatedRoleScope)
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, "Unsupported role query scope");
        var session = PassportSession(request);
        if (session is null || await ActiveUserAsync(session).ConfigureAwait(false) is null)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Invalid passport session");

        // The client opens the server selection on every start until the account has a role on a listed server.
        // Game roles are owned by the game server, so report the only listed world without role details.
        return PassportResponse(new {
            list = new[] {
                new SdkRoleInfo {
                    ServerId = options.Value.WorldId.ToString(CultureInfo.InvariantCulture),
                    ServerName = options.Value.WorldName,
                    RoleUid = session.ChannelUid
                }
            }
        });
    }

    [HttpPost("/api/v3/passport/authorize")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> AuthorizePassport()
    {
        var parse = await ParseEnvelope<PassportRequest>(await ReadBodyAsync()).ConfigureAwait(false);
        if (parse.Error is { } error) return AuthFailure(SdkErrorCodes.InvalidExtraParams, error);
        var request = parse.Value!;
        if (string.IsNullOrWhiteSpace(request.Udid))
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, "Missing passport device");
        var session = PassportSession(request);
        if (session is null || await ActiveUserAsync(session).ConfigureAwait(false) is null)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Invalid passport session");
        var ticket = sessions.AuthorizePassport(session, request.Udid);
        return ticket is not null ? PassportResponse(new { ticket })
            : AuthFailure(SdkErrorCodes.InvalidCredentials, "Passport session expired");
    }

    [HttpPost("/api/v3/passport/identity-token/issue")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> IssueIdentityToken()
    {
        var parse = await ParseEnvelope<PassportRequest>(await ReadBodyAsync()).ConfigureAwait(false);
        if (parse.Error is { } error) return AuthFailure(SdkErrorCodes.InvalidExtraParams, error);
        var request = parse.Value!;
        var session = PassportSession(request);
        if (session is null || await ActiveUserAsync(session).ConfigureAwait(false) is null)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Invalid passport session");

        return PassportResponse(new PassportIdentityTokenResponse {
            IdentityToken = Guid.CreateVersion7().ToString("N"),
            ExpireDuration = options.Value.TokenTtlSeconds
        });
    }

    [HttpPost("/api/passport/relations")]
    [HttpPost("/api/v3/passport/relations")]
    public IActionResult PassportRelations() => PassportResponse(new PassportRelationsResponse());

    [HttpPost("/api/passport-marketing-sub/query")]
    [HttpPost("/api/v3/passport-marketing-sub/query")]
    [HttpPost("/api/passport-marketing-sub/enable")]
    [HttpPost("/api/v3/passport-marketing-sub/enable")]
    [HttpPost("/api/passport-marketing-sub/disable")]
    [HttpPost("/api/v3/passport-marketing-sub/disable")]
    public IActionResult PassportMarketingSub() =>
        PassportResponse(new PassportMarketingSubResponse { SubStatus = 1 });

    [HttpPost("/api/v3/generateRefreshToken")]
    public IActionResult GenerateRefreshToken() =>
        PassportResponse(new PassportRefreshTokenResponse {
            RefreshToken = Guid.CreateVersion7().ToString("N")
        });

    [HttpPost("/api/v3/getLoginState")]
    public IActionResult GetLoginState() =>
        PassportResponse(new PassportLoginStateResponse { State = 0 });

    private SessionStore.SessionEntry? PassportSession(PassportRequest request)
    {
        var session = sessions.Get(request.HeiToken);
        return session is not null && sessions.GetByChannelToken(request.ChannelToken) == session ? session : null;
    }

    private IActionResult PassportResponse<T>(T data) =>
        Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(data))));
}
