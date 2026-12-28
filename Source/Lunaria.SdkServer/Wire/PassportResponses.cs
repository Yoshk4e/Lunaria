using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record PassportIdentityTokenResponse
{
    [JsonPropertyName("identityToken")]
    public required string IdentityToken { get; init; }

    [JsonPropertyName("expireDuration")]
    public int ExpireDuration { get; init; }
}

public sealed record PassportRelationsResponse;

public sealed record PassportMarketingSubResponse
{
    [JsonPropertyName("subStatus")]
    public int SubStatus { get; init; }
}

public sealed record PassportRefreshTokenResponse
{
    [JsonPropertyName("refreshToken")]
    public required string RefreshToken { get; init; }
}

public sealed record PassportLoginStateResponse
{
    [JsonPropertyName("state")]
    public int State { get; init; }
}
