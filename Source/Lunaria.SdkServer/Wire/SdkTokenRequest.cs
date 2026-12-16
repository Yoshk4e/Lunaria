using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record SdkTokenRequest
{
    [JsonPropertyName("heiToken")]
    public string HeiToken { get; init; } = "";

    [JsonPropertyName("channelToken")]
    public string ChannelToken { get; init; } = "";

    [JsonPropertyName("channelName")]
    public string ChannelName { get; init; } = "";

    [JsonPropertyName("subChannelName")]
    public string SubChannelName { get; init; } = "";

    [JsonPropertyName("serverNode")]
    public string ServerNode { get; init; } = "";

    [JsonPropertyName("appId")]
    public string AppId { get; init; } = "";

    [JsonPropertyName("platform")]
    public string Platform { get; init; } = "";

    [JsonPropertyName("udid")]
    public string Udid { get; init; } = "";

    [JsonPropertyName("avatarPermission")]
    public string AvatarPermission { get; init; } = "";
}
