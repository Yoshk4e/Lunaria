using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record QualityDeviceData;

public sealed record LocalizationVersionResponse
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

public sealed record DynamicDcConfigResponse
{
    [JsonPropertyName("code")]
    public int Code { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("ret")]
    public string? Ret { get; init; }
}

public sealed record QueryAllProductsResponse
{
    [JsonPropertyName("version")]
    public int Version { get; init; }

    [JsonPropertyName("countryCode")]
    public string CountryCode { get; init; } = "";

    [JsonPropertyName("products")]
    public IReadOnlyList<object> Products { get; init; } = [];
}

public sealed record CompliancePolicyResponse
{
    [JsonPropertyName("decision")]
    public string Decision { get; init; } = "";

    [JsonPropertyName("pageBlocking")]
    public bool PageBlocking { get; init; }

    [JsonPropertyName("currentActionAllowed")]
    public bool CurrentActionAllowed { get; init; }

    [JsonPropertyName("ageTag")]
    public string AgeTag { get; init; } = "";

    [JsonPropertyName("age")]
    public int Age { get; init; }

    [JsonPropertyName("residenceCountry")]
    public string ResidenceCountry { get; init; } = "";

    [JsonPropertyName("openEvaluate")]
    public bool OpenEvaluate { get; init; }

    [JsonPropertyName("requiredActions")]
    public IReadOnlyList<object> RequiredActions { get; init; } = [];
}

public sealed record CubeResponse<T>
{
    [JsonPropertyName("code")]
    public int Code { get; init; }

    [JsonPropertyName("msg")]
    public string Msg { get; init; } = "ok";

    [JsonPropertyName("data")]
    public required T Data { get; init; }
}

public sealed record CubeRealNamesData
{
    [JsonPropertyName("info")]
    public required CubeRealNameInfo Info { get; init; }
}

public sealed record CubeRealNameInfo
{
    [JsonPropertyName("age")]
    public int Age { get; init; }

    [JsonPropertyName("isAdult")]
    public string IsAdult { get; init; } = "";

    [JsonPropertyName("status")]
    public int Status { get; init; }

    [JsonPropertyName("joinedGuidance")]
    public bool JoinedGuidance { get; init; }

    [JsonPropertyName("ruleSource")]
    public string RuleSource { get; init; } = "";

    [JsonPropertyName("payRuleSource")]
    public string PayRuleSource { get; init; } = "";

    [JsonPropertyName("remainPaymentAmount")]
    public int RemainPaymentAmount { get; init; }

    [JsonPropertyName("paymentSingleLimit")]
    public int PaymentSingleLimit { get; init; }

    [JsonPropertyName("paymentDailyLimit")]
    public int PaymentDailyLimit { get; init; }

    [JsonPropertyName("paymentMonthlyLimit")]
    public int PaymentMonthlyLimit { get; init; }

    [JsonPropertyName("paymentRestoreTime")]
    public long PaymentRestoreTime { get; init; }

    [JsonPropertyName("restoreRemainPaymentAmount")]
    public int RestoreRemainPaymentAmount { get; init; }

    [JsonPropertyName("forbiddenPaymentReason")]
    public string ForbiddenPaymentReason { get; init; } = "";

    [JsonPropertyName("timeRuleSource")]
    public string TimeRuleSource { get; init; } = "";

    [JsonPropertyName("serverTimestamp")]
    public long ServerTimestamp { get; init; }

    [JsonPropertyName("remainGameTime")]
    public int RemainGameTime { get; init; }

    [JsonPropertyName("gameTimeRestoreTime")]
    public long GameTimeRestoreTime { get; init; }

    [JsonPropertyName("restoreRemainGameTime")]
    public int RestoreRemainGameTime { get; init; }

    [JsonPropertyName("forbiddenGameReason")]
    public string ForbiddenGameReason { get; init; } = "";

    [JsonPropertyName("agreeToShare")]
    public bool AgreeToShare { get; init; }
}

public sealed record CubeGameTimeData
{
    [JsonPropertyName("remainGameTime")]
    public int RemainGameTime { get; init; }
}

public sealed record CubePaymentsData
{
    [JsonPropertyName("remainPaymentAmount")]
    public int RemainPaymentAmount { get; init; }
}

public sealed record CubeGeoIpsData
{
    [JsonPropertyName("isBlockLan")]
    public bool IsBlockLan { get; init; }
}
