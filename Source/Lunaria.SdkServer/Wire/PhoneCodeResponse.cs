using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record PhoneCodeResponse
{
    [JsonPropertyName("codeLength")]
    public int CodeLength { get; init; }

    [JsonPropertyName("coolDownSeconds")]
    public int CoolDownSeconds { get; init; }
}
