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
        Ok(new DynamicDcConfigResponse { Code = 0, Message = null, Ret = null });

    [HttpPost("/apiv3/game/client/queryAllProducts")]
    public IActionResult QueryAllProducts() =>
        Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(new QueryAllProductsResponse {
            Version = 1,
            CountryCode = "CN",
            Products = []
        }))));

    [HttpPost("/api/compliance/policy/evaluate")]
    [HttpPost("/api/v3/compliance/policy/evaluate")]
    public IActionResult EvaluateCompliancePolicy() =>
        Ok(new SafeLoginResponse(0, "", crypto.Encrypt(WireJson.Serialize(new CompliancePolicyResponse {
            Decision = "ALLOW",
            PageBlocking = false,
            CurrentActionAllowed = true,
            AgeTag = "ADULT",
            Age = 25,
            ResidenceCountry = "CN",
            OpenEvaluate = false,
            RequiredActions = []
        }))));

    [HttpGet("/api/v1/realnames")]
    [HttpPost("/api/v1/realnames")]
    [HttpPost("/api/v1/share_realnames")]
    public IActionResult CubeRealNames() =>
        Ok(new CubeResponse<CubeRealNamesData> {
            Code = 0,
            Msg = "ok",
            Data = new CubeRealNamesData {
                Info = new CubeRealNameInfo {
                    Age = 25,
                    IsAdult = "adult",
                    Status = 1,
                    JoinedGuidance = false,
                    RuleSource = "",
                    PayRuleSource = "",
                    RemainPaymentAmount = 9999999,
                    PaymentSingleLimit = 9999999,
                    PaymentDailyLimit = 9999999,
                    PaymentMonthlyLimit = 9999999,
                    PaymentRestoreTime = 0,
                    RestoreRemainPaymentAmount = 9999999,
                    ForbiddenPaymentReason = "",
                    TimeRuleSource = "",
                    ServerTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    RemainGameTime = -1,
                    GameTimeRestoreTime = 0,
                    RestoreRemainGameTime = -1,
                    ForbiddenGameReason = "",
                    AgreeToShare = false
                }
            }
        });

    [HttpPost("/api/v1/statuses")]
    [HttpPost("/api/v1/relations")]
    [HttpPost("/api/v1/heartbeats")]
    public IActionResult CubeAck() =>
        Ok(new CubeResponse<CubeGameTimeData> {
            Code = 0,
            Msg = "ok",
            Data = new CubeGameTimeData { RemainGameTime = -1 }
        });

    [HttpGet("/api/v1/payments")]
    [HttpPost("/api/v1/payments")]
    public IActionResult CubePayments() =>
        Ok(new CubeResponse<CubePaymentsData> {
            Code = 0,
            Msg = "ok",
            Data = new CubePaymentsData { RemainPaymentAmount = 9999999 }
        });

    [HttpGet("/api/v1/geoips")]
    [HttpPost("/api/v1/geoips")]
    public IActionResult CubeGeoIps() =>
        Ok(new CubeResponse<CubeGeoIpsData> {
            Code = 0,
            Msg = "ok",
            Data = new CubeGeoIpsData { IsBlockLan = false }
        });
}
