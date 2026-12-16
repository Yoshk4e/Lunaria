using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record LoginData
{
    [JsonPropertyName("channelToken")]
    public required string ChannelToken { get; init; }

    [JsonPropertyName("channelUid")]
    public required string ChannelUid { get; init; }

    [JsonPropertyName("expireTime")]
    public required long ExpireTime { get; init; }

    [JsonPropertyName("heiToken")]
    public required string HeiToken { get; init; }

    [JsonPropertyName("sdkUid")]
    public required string SdkUid { get; init; }

    [JsonPropertyName("subChannelName")]
    public required string SubChannelName { get; init; }

    [JsonPropertyName("unionid")]
    public required string Unionid { get; init; }

    [JsonPropertyName("nickname")]
    public string Nickname { get; init; } = "";

    [JsonPropertyName("headImgurl")]
    public string HeadImgurl { get; init; } = "";

    [JsonPropertyName("channelName")]
    public string ChannelName { get; init; } = "";

    [JsonPropertyName("userAccountId")]
    public string UserAccountId { get; init; } = "";

    [JsonPropertyName("userLoginTime")]
    public string UserLoginTime { get; init; } = "";

    [JsonPropertyName("extraParams")]
    public string ExtraParams { get; init; } = "{}";

    [JsonPropertyName("cacheHistory")]
    public bool CacheHistory { get; init; }

    [JsonPropertyName("type")]
    public string Type { get; init; } = "";

    [JsonPropertyName("area")]
    public string Area { get; init; } = "";

    [JsonPropertyName("serverId")]
    public string ServerId { get; init; } = "";

    [JsonPropertyName("whiteServerList")]
    public string WhiteServerList { get; init; } = "";

    [JsonPropertyName("status")]
    public long Status { get; init; }

    [JsonPropertyName("firstLoginToApp")]
    public bool FirstLoginToApp { get; init; }

    [JsonPropertyName("passportId")]
    public string PassportId { get; init; } = "";

    [JsonPropertyName("identityType")]
    public int IdentityType { get; init; }

    [JsonPropertyName("roleInfoList")]
    public SdkRoleInfo[] RoleInfoList { get; init; } = [];
}
