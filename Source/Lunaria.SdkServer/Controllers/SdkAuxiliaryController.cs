using System.Text.Json.Serialization;
using Lunaria.SdkServer.Services;
using Lunaria.SdkServer.Wire;
using Microsoft.AspNetCore.Mvc;

namespace Lunaria.SdkServer.Controllers;

/// <summary>
/// Small auxiliary endpoints used by the native HeSDK before account login.
/// </summary>
[ApiController]
public sealed class SdkAuxiliaryController(SdkCrypto crypto) : ControllerBase
{
    private const string LocalizationVersion = "v20261210009";

    [HttpPost("/api/v3/localization/getCurrentVersion")]
    public IActionResult CurrentLocalizationVersion() =>
        Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(new LocalizationVersionResponse {
            ClientType = "pc",
            CdnUrl = "",
            AppId = "silver",
            FileKey = "",
            Version = LocalizationVersion,
            Fallback = false,
            Platform = "windows_release",
            Md5 = ""
        }))));

    [HttpPost("/api/dynamicDcConfig/getDynamicDcConfig")]
    public IActionResult DynamicConfig() =>
        Ok(new { code = 0, message = (string?)null, ret = (string?)null });

    [HttpPost("/apiv3/game/client/queryAllProducts")]
    public IActionResult QueryAllProducts() =>
        Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(new {
            version = 1,
            countryCode = "CN",
            products = Array.Empty<object>()
        }))));

    [HttpPost("/api/compliance/policy/evaluate")]
    [HttpPost("/api/v3/compliance/policy/evaluate")]
    public IActionResult EvaluateCompliancePolicy() =>
        Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(new {
            decision = "ALLOW",
            pageBlocking = false,
            currentActionAllowed = true,
            ageTag = "ADULT",
            age = 25,
            residenceCountry = "CN",
            openEvaluate = false,
            requiredActions = Array.Empty<object>()
        }))));

    [HttpGet("/api/v1/realnames")]
    [HttpPost("/api/v1/realnames")]
    [HttpPost("/api/v1/share_realnames")]
    public IActionResult CubeRealNames() =>
        Ok(new {
            code = 0,
            msg = "ok",
            data = new {
                info = new {
                    age = 25,
                    isAdult = "adult",
                    status = 1,
                    joinedGuidance = false,
                    ruleSource = "",
                    payRuleSource = "",
                    remainPaymentAmount = 9999999,
                    paymentSingleLimit = 9999999,
                    paymentDailyLimit = 9999999,
                    paymentMonthlyLimit = 9999999,
                    paymentRestoreTime = 0,
                    restoreRemainPaymentAmount = 9999999,
                    forbiddenPaymentReason = "",
                    timeRuleSource = "",
                    serverTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    remainGameTime = -1,
                    gameTimeRestoreTime = 0,
                    restoreRemainGameTime = -1,
                    forbiddenGameReason = "",
                    agreeToShare = false
                }
            }
        });

    [HttpPost("/api/v1/statuses")]
    [HttpPost("/api/v1/relations")]
    [HttpPost("/api/v1/heartbeats")]
    public IActionResult CubeAck() =>
        Ok(new {
            code = 0,
            msg = "ok",
            data = new {
                remainGameTime = -1
            }
        });

    [HttpGet("/api/v1/payments")]
    [HttpPost("/api/v1/payments")]
    public IActionResult CubePayments() =>
        Ok(new {
            code = 0,
            msg = "ok",
            data = new {
                remainPaymentAmount = 9999999
            }
        });

    [HttpGet("/api/v1/geoips")]
    [HttpPost("/api/v1/geoips")]
    public IActionResult CubeGeoIps() =>
        Ok(new {
            code = 0,
            msg = "ok",
            data = new {
                isBlockLan = false
            }
        });

    private sealed class LocalizationVersionResponse
    {
        [JsonPropertyName("clientType")]
        public string ClientType { get; init; } = "";

        [JsonPropertyName("cdnUrl")]
        public string CdnUrl { get; init; } = "";

        [JsonPropertyName("appId")]
        public string AppId { get; init; } = "";

        [JsonPropertyName("fileKey")]
        public string FileKey { get; init; } = "";

        [JsonPropertyName("version")]
        public string Version { get; init; } = "";

        [JsonPropertyName("fallback")]
        public bool Fallback { get; init; }

        [JsonPropertyName("platform")]
        public string Platform { get; init; } = "";

        [JsonPropertyName("md5")]
        public string Md5 { get; init; } = "";
    }
}
