using System.Text.Json;
using Lunaria.SdkServer.Persistence;
using Lunaria.SdkServer.Services;
using Lunaria.SdkServer.Wire;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Lunaria.SdkServer.Controllers;


[ApiController]
public sealed partial class AuthController(
    SdkCrypto crypto,
    UserRepository users,
    SessionStore sessions,
    PasswordHasher hasher,
    LastLoginTracker lastLogin,
    IOptions<SdkServerOptions> options,
    ILogger<AuthController> logger
) : ControllerBase
{
    private const int LoginFailureLockThreshold = 5;

    [HttpPost("/api/safeLogin")]
    [HttpPost("/api/v3/safeLogin")]
    [HttpPost("/api/v3/webLogin")]
    [HttpPost("/v3/api/v3/webLogin")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> SafeLogin()
    {
        var body = await ReadBodyAsync().ConfigureAwait(false);
        var parse = await ParseEnvelope<SdkLoginRequest>(body).ConfigureAwait(false);


        if (parse.Error is { } envelopeError)
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, envelopeError);

        var payload = parse.Value!;

        logger.LogInformation("SDK login request: platform {Platform}, channel {Channel}, sub {Sub}, app {AppId}, node {Node}",
            payload.Platform, payload.ChannelName, payload.SubChannelName, payload.AppId, payload.ServerNode);

        if (IsPhoneLogin(payload))
            return await PhoneLoginAsync(payload).ConfigureAwait(false);

        if (WireJson.Deserialize<ExtraParamsEmail>(payload.ExtraParams) is not { } extraParams)
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, "Failed to parse extraParams");

        if (!IsChannelSupported(payload.ChannelName, payload.SubChannelName))
        {
            logger.LogWarning("unsupported channel {Channel}/{SubChannel}", payload.ChannelName, payload.SubChannelName);

            return AuthFailure(SdkErrorCodes.ChannelNotSupported,
                $"Unsupported channel: {payload.ChannelName}, sub_channel: {payload.SubChannelName}");
        }

        var user = await users.FindByEmailAsync(extraParams.Account).ConfigureAwait(false);

        if (user is null)
        {
            await CountFailureAsync(extraParams.Account).ConfigureAwait(false);
            logger.LogWarning("authentication failed: unknown account");

            return AuthFailure(SdkErrorCodes.InvalidCredentials,
                $"Invalid credentials for account: {extraParams.Account}");
        }

        if (user.Locked)
        {
            await CountFailureAsync(extraParams.Account).ConfigureAwait(false);
            return AuthFailure(SdkErrorCodes.AccountLocked, $"Account locked: {extraParams.Account}");
        }

        if (!hasher.Verify(extraParams.Password, user.PasswordHash))
        {
            await CountFailureAsync(extraParams.Account).ConfigureAwait(false);
            logger.LogWarning("authentication failed: bad password");

            return AuthFailure(SdkErrorCodes.InvalidCredentials,
                $"Invalid credentials for account: {extraParams.Account}");
        }

        await users.ResetFailedAttemptsAsync(extraParams.Account).ConfigureAwait(false);

        try
        {
            await users.UpdateLastLoginAsync(user.Id).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "failed to update last login");
        }

        return IssueLogin(user, payload.ChannelName, payload.SubChannelName);
    }

    private async Task<IActionResult> PhoneLoginAsync(SdkLoginRequest payload)
    {
        var rawPhone = FirstNonEmpty(
            payload.Phone,
            payload.Account,
            ReadExtraParam(payload.ExtraParams, "phone", "account", "mobile"));
        var code = FirstNonEmpty(
            payload.Code,
            ReadExtraParam(payload.ExtraParams, "code", "verifyCode", "smsCode"));
        var phone = NormalizePhone(rawPhone);
        if (phone.Length == 0 || string.IsNullOrWhiteSpace(code))
        {
            logger.LogWarning("phone login rejected: rawPhone='{RawPhone}', codeLen={CodeLen}, extra='{Extra}'",
                rawPhone, code.Length, payload.ExtraParams);
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Invalid phone or verification code");
        }

        var user = await users.FindByEmailAsync(phone).ConfigureAwait(false);
        if (user is null)
            user = await users.CreateAsync(phone, hasher.Hash(code), phone).ConfigureAwait(false);

        if (user.Locked)
            return AuthFailure(SdkErrorCodes.AccountLocked, $"Account locked: {phone}");

        await users.ResetFailedAttemptsAsync(phone).ConfigureAwait(false);
        await users.UpdateLastLoginAsync(user.Id).ConfigureAwait(false);
        logger.LogInformation("phone login successful for {Phone}", phone);
        return IssueLogin(user, string.IsNullOrWhiteSpace(payload.ChannelName) ? "mobile" : payload.ChannelName,
            ResolvePhoneSubChannel(payload));
    }

    [HttpPost("/api/safeCode")]
    [HttpPost("/api/v3/safeCode")]
    [HttpPost("/v3/api/v3/safeCode")]
    [HttpPost("/api/safeCode2")]
    [HttpPost("/api/v3/safeCode2")]
    [HttpPost("/v3/api/v3/safeCode2")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> SendPhoneCode()
    {
        var parse = await ParseEnvelope<SdkLoginRequest>(await ReadBodyAsync()).ConfigureAwait(false);
        if (parse.Error is { } error)
            return AuthFailure(SdkErrorCodes.InvalidExtraParams, error);

        var rawPhone = FirstNonEmpty(
            parse.Value!.Phone,
            parse.Value.Account,
            ReadExtraParam(parse.Value.ExtraParams, "phone", "account", "mobile"));
        var phone = NormalizePhone(rawPhone);
        if (phone.Length == 0)
            return AuthFailure(SdkErrorCodes.InvalidCredentials, "Invalid phone number");

        logger.LogInformation("phone verification code accepted for {Phone} (use any 4-digit code e.g. 1111)", phone);
        return Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(new {
            codeLength = 4,
            coolDownSeconds = 60
        }))));
    }

    private static bool IsPhoneLogin(SdkLoginRequest payload) =>
        !string.IsNullOrWhiteSpace(payload.Phone) || !string.IsNullOrWhiteSpace(payload.Code) ||
        payload.ChannelName.Equals("phone", StringComparison.OrdinalIgnoreCase) ||
        payload.ChannelName.Equals("sms", StringComparison.OrdinalIgnoreCase) ||
        payload.ChannelName.Equals("mobile", StringComparison.OrdinalIgnoreCase) ||
        payload.ChannelName.Equals("mobile_onekey", StringComparison.OrdinalIgnoreCase) ||
        payload.SubChannelName.Equals("sms", StringComparison.OrdinalIgnoreCase) ||
        !string.IsNullOrWhiteSpace(ReadExtraParam(payload.ExtraParams, "code", "verifyCode", "smsCode"));

    private static string FirstNonEmpty(params string[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }
        return "";
    }

    private static string ReadExtraParam(string? extraParams, params string[] names)
    {
        if (string.IsNullOrWhiteSpace(extraParams))
            return "";

        try
        {
            using var document = JsonDocument.Parse(extraParams);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return "";

            foreach (var name in names)
            {
                if (document.RootElement.TryGetProperty(name, out var prop) &&
                    prop.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(prop.GetString()))
                    return prop.GetString()!;
            }
        }
        catch (JsonException)
        {
        }

        return "";
    }

    private static string ResolvePhoneSubChannel(SdkLoginRequest payload)
    {
        if (!string.IsNullOrWhiteSpace(payload.SubChannelName))
            return payload.SubChannelName;

        if (!string.IsNullOrWhiteSpace(payload.ExtraParams))
        {
            try
            {
                using var document = JsonDocument.Parse(payload.ExtraParams);
                if (document.RootElement.TryGetProperty("sub_channel", out var subChannel) &&
                    subChannel.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(subChannel.GetString()))
                    return subChannel.GetString()!;
            }
            catch (JsonException)
            {
            }
        }

        return "sms";
    }

    private static string NormalizePhone(string value)
    {
        var normalized = new string(value.Where(character => char.IsDigit(character) || character == '+').ToArray());
        return normalized.Length == 0 || normalized[0] == '+' ? normalized : $"+{normalized}";
    }

    [HttpPost("/api/risk/checkAccount")]
    [HttpPost("/api/v3/risk/checkAccount")]
    [EnableRateLimiting("risk")]
    public async Task<IActionResult> CheckRiskAccount()
    {
        var body = await ReadBodyAsync().ConfigureAwait(false);
        var parse = await ParseEnvelope<RiskCheckAccountRequest>(body).ConfigureAwait(false);

        if (parse.Error is { } error)
        {
            return Ok(new RiskCheckAccountResponse(parse.Code ?? 0, error,
                EncryptedResult(new AccountCheckResult())));
        }

        var request = parse.Value!;

        logger.LogInformation("risk check account request: platform {Platform}, channel {Channel}",
            request.Platform, request.ChannelName);

        var accountStatus = 0;

        try
        {
            var user = await users.FindByEmailAsync(request.Account).ConfigureAwait(false);

            accountStatus = user switch {
                { Locked: true } => 100,
                not null => 1,
                null => 0
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "user lookup failed during risk check");
        }

        var result = new AccountCheckResult {
            AccountStatus = accountStatus,
            FirstBinding = accountStatus == 1 && NeedsDeviceBinding(request),
            Matching = accountStatus == 1
        };

        return Ok(new RiskCheckAccountResponse(Code: 0, "", EncryptedResult(result)));
    }

    private async Task<string> ReadBodyAsync()
    {
        using var reader = new StreamReader(Request.Body);
        return await reader.ReadToEndAsync().ConfigureAwait(false);
    }

    private async ValueTask<Envelope<T>> ParseEnvelope<T>(string body) where T : class
    {
        var isJson = Request.ContentType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true;
        string? dataField = null;

        if (isJson)
        {
            try
            {
                using var document = JsonDocument.Parse(body);

                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    document.RootElement.TryGetProperty("data", out var data) &&
                    data.ValueKind == JsonValueKind.String)
                {
                    dataField = data.GetString();
                }
            }
            catch (JsonException)
            {
            }
        } else
        {
            var fields = ParseFormBody(body);
            dataField = fields.GetValueOrDefault("data");
        }

        if (dataField is not null)
        {
            if (dataField.Length == 0)
                return new Envelope<T>(Value: null, Code: 1, "Empty data field");

            try
            {
                var decrypted = crypto.Decrypt(dataField);

                if (WireJson.Deserialize<T>(decrypted) is { } parsed)
                    return new Envelope<T>(parsed, Code: null, Error: null);

                return new Envelope<T>(Value: null, Code: 2, "Invalid payload");
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning("data decrypt failed: {Message}", ex.Message);
                return new Envelope<T>(Value: null, Code: 3, $"Decryption error: {ex.Message}");
            }
        }

        if (WireJson.Deserialize<T>(body) is { } direct)
            return new Envelope<T>(direct, Code: null, Error: null);

        return new Envelope<T>(Value: null, Code: 4, "Invalid request");
    }

    private static Dictionary<string, string> ParseFormBody(string body)
    {
        var result = new Dictionary<string, string>();

        foreach (var pair in body.Split(separator: '&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split(separator: '=', count: 2);

            if (parts.Length == 2)
                result[Uri.UnescapeDataString(parts[0])] = Uri.UnescapeDataString(parts[1]);
        }
        return result;
    }

    private string EncryptedResult(AccountCheckResult result)
    {
        try
        {
            return crypto.Encrypt(WireJson.Serialize(result));
        }
        catch (InvalidOperationException ex)
        {
            logger.LogError("failed to encrypt risk check result: {Message}", ex.Message);
            return "";
        }
    }

    private IActionResult AuthFailure(int code, string message) =>
        SdkV3Middleware.SessionFor(HttpContext) is not null
            ? Ok(new SafeLoginResponse(code, message))
            : Unauthorized(new SafeLoginResponse(code, message));

    private async Task CountFailureAsync(string account)
    {
        try
        {
            await users.IncrementAndLockIfOverAsync(account, LoginFailureLockThreshold).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "failed to increment failed attempts");
        }
    }

    private static bool IsChannelSupported(string channel, string subChannel) =>
        (channel, subChannel) switch {
            ("email", "onekey") => true,
            ("email", "default") => true,
            ("guest", "device") => true,
            ("device", "auto") => true,
            _ => false
        };

    private sealed record Envelope<T>(T? Value, int? Code, string? Error);
}
