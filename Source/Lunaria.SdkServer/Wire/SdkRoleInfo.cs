using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record SdkRoleInfo
{
    [JsonPropertyName("appId")]
    public string AppId { get; init; } = "";

    [JsonPropertyName("appName")]
    public string AppName { get; init; } = "";

    [JsonPropertyName("serverId")]
    public string ServerId { get; init; } = "";

    [JsonPropertyName("serverKeyName")]
    public string ServerKeyName { get; init; } = "";

    [JsonPropertyName("serverName")]
    public string ServerName { get; init; } = "";

    [JsonPropertyName("roleUid")]
    public string RoleUid { get; init; } = "";

    [JsonPropertyName("roleName")]
    public string RoleName { get; init; } = "";

    [JsonPropertyName("headImg")]
    public string HeadImg { get; init; } = "";

    [JsonPropertyName("serverType")]
    public string ServerType { get; init; } = "";

    [JsonPropertyName("bindingType")]
    public string BindingType { get; init; } = "";

    [JsonPropertyName("bindAt")]
    public long BindAt { get; init; }

    [JsonPropertyName("channelName")]
    public string ChannelName { get; init; } = "";

    [JsonPropertyName("roleStatus")]
    public int RoleStatus { get; init; }

    [JsonPropertyName("updatedAt")]
    public long UpdatedAt { get; init; }
}
