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

        // This SDK has no passport role associations; game roles remain owned by the game server.
        return PassportResponse(new { list = Array.Empty<SdkRoleInfo>() });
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

    private SessionStore.SessionEntry? PassportSession(PassportRequest request)
    {
        var session = sessions.Get(request.HeiToken);
        return session is not null && sessions.GetByChannelToken(request.ChannelToken) == session ? session : null;
    }

    private IActionResult PassportResponse<T>(T data) =>
        Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(data))));
}
