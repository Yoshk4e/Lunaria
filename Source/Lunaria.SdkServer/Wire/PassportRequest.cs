using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record PassportRequest
{
    [JsonPropertyName("channelToken")]
    public string ChannelToken { get; init; } = "";

    [JsonPropertyName("heiToken")]
    public string HeiToken { get; init; } = "";

    [JsonPropertyName("roleQueryScope")]
    public string RoleQueryScope { get; init; } = "";

    [JsonPropertyName("udid")]
    public string Udid { get; init; } = "";
}
