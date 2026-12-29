using Lunaria.SdkServer.Persistence;
using Lunaria.SdkServer.Services;
using Lunaria.SdkServer.Wire;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Lunaria.SdkServer.Controllers;

public sealed partial class AuthController
{
    [HttpPost("/api/v3/historicalSafeLogin")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> HistoricalLogin()
    {
        var parse = await ParseEnvelope<SdkLoginRequest>(await ReadBodyAsync()).ConfigureAwait(false);
        if (parse.Error is { } error)
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, error);

        var request = parse.Value!;
        var entry = sessions.GetByChannelToken(request.ChannelToken);
        if (entry is null || request.ChannelUid != entry.ChannelUid ||
            request.ChannelName != entry.ChannelName || request.SubChannelName != entry.SubChannelName)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Cached login expired or invalid");

        var user = await ActiveUserAsync(entry).ConfigureAwait(false);
        if (user is null)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Cached account unavailable");

        logger.LogInformation("SDK historical login accepted for {ChannelUid}", entry.ChannelUid);
        return IssueLogin(user, entry.ChannelName, entry.SubChannelName);
    }

    [HttpPost("/api/v3/fetchCurrentToken")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> FetchCurrentToken()
    {
        var parse = await ParseEnvelope<SdkTokenRequest>(await ReadBodyAsync()).ConfigureAwait(false);
        if (parse.Error is { } error)
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, error);

        var request = parse.Value!;
        var entry = sessions.Get(request.HeiToken);
        if (entry is null || sessions.GetByChannelToken(request.ChannelToken) != entry ||
            request.ChannelName != entry.ChannelName || request.SubChannelName != entry.SubChannelName)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "SDK session expired or invalid");

        var user = await ActiveUserAsync(entry).ConfigureAwait(false);
        if (user is null)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "SDK account unavailable");

        logger.LogDebug("SDK current token fetched for {ChannelUid}", entry.ChannelUid);
        // The client calls this at every start instead of logging in again.
        return LoginResponse(user, sessions.Renew(entry, options.Value.TokenTtlSeconds));
    }

    [HttpPost("/api/v3/risk/bindDevice")]
    [EnableRateLimiting("risk")]
    public async Task<IActionResult> BindDevice()
    {
        var parse = await ParseEnvelope<RiskBindDeviceRequest>(await ReadBodyAsync()).ConfigureAwait(false);
        if (parse.Error is { } error)
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, error);

        var request = parse.Value!;
        var entry = sessions.GetBySdkUid(request.SdkUid);
        if (entry is null || string.IsNullOrEmpty(request.Udid) ||
            request.PassportId != entry.UserId.ToString("N") || request.Account != entry.Email ||
            request.ChannelUid != entry.ChannelUid || request.ChannelName != entry.ChannelName ||
            request.SubChannelName != entry.SubChannelName || await ActiveUserAsync(entry).ConfigureAwait(false) is null)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Invalid SDK device binding session");

        sessions.BindDevice(entry, request.Udid, request.DeviceBoardUuid);
        logger.LogInformation("SDK device bound for {ChannelUid}", entry.ChannelUid);
        return Ok(new SafeLoginResponse(0, "", crypto.Encrypt("{}")));
    }

    private bool NeedsDeviceBinding(RiskCheckAccountRequest request)
    {
        var entry = sessions.GetBySdkUid(request.SdkUid);
        return entry is not null && request.Account == entry.Email &&
            request.PassportId == entry.UserId.ToString("N") && request.ChannelName == entry.ChannelName &&
            !string.IsNullOrEmpty(request.Udid) && !sessions.IsDeviceBound(entry, request.Udid, request.DeviceBoardUuid);
    }

    private async Task<SdkUser?> ActiveUserAsync(SessionStore.SessionEntry entry)
    {
        var user = await users.FindByEmailAsync(entry.Email).ConfigureAwait(false);
        return user is { Locked: false } && user.Id == entry.UserId ? user : null;
    }

    private IActionResult IssueLogin(SdkUser user, string channel, string subChannel)
    {
        var entry = sessions.CreateSession(user.Id, user.Email, options.Value.TokenTtlSeconds, channel, subChannel);
        lastLogin.Record(user.Email);
        logger.LogInformation("login successful: sdk_uid {SdkUid}, channel_uid {ChannelUid}", entry.SdkUid, entry.ChannelUid);
        return LoginResponse(user, entry);
    }

    private IActionResult LoginResponse(SdkUser user, SessionStore.SessionEntry entry)
    {
        var login = new LoginData {
            ChannelToken = entry.ChannelToken,
            ChannelUid = entry.ChannelUid,
            ExpireTime = entry.ExpiresAtUnixSeconds * 1000,
            HeiToken = entry.HeiToken,
            SdkUid = entry.SdkUid,
            SubChannelName = entry.SubChannelName,
            Unionid = entry.Email,
            ChannelName = entry.ChannelName,
            UserAccountId = entry.Email,
            PassportId = entry.UserId.ToString("N"),
            Nickname = user.Nickname ?? "",
            HeadImgurl = user.AvatarUrl ?? "",
            UserLoginTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(
                System.Globalization.CultureInfo.InvariantCulture),
            CacheHistory = SdkV3Middleware.SessionFor(HttpContext) is not null,
            Status = 1
        };
        return Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(login))));
    }
}
