using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record ExtraParamsPhone
{
    [JsonPropertyName("phone")]
    public string Phone { get; init; } = "";

    [JsonPropertyName("account")]
    public string Account { get; init; } = "";

    [JsonPropertyName("mobile")]
    public string Mobile { get; init; } = "";

    [JsonPropertyName("code")]
    public string Code { get; init; } = "";

    [JsonPropertyName("verifyCode")]
    public string VerifyCode { get; init; } = "";

    [JsonPropertyName("smsCode")]
    public string SmsCode { get; init; } = "";

    [JsonPropertyName("sub_channel")]
    public string SubChannel { get; init; } = "";

    [JsonPropertyName("jssdkPlatform")]
    public string JsSdkPlatform { get; init; } = "";
}
