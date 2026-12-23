using System.Text.Json.Serialization;

namespace Lunaria.SdkServer.Wire;

public sealed record BootstrapResponse<T>
{
    [JsonPropertyName("ReqResult")]
    public string ReqResult { get; init; } = "OK";

    [JsonPropertyName("ErrorCode")]
    public string ErrorCode { get; init; } = "";

    [JsonPropertyName("Ext")]
    public string Ext { get; init; } = "";

    [JsonPropertyName("Data")]
    public required T Data { get; init; }
}

public sealed record ClientUrlData(bool Audit, string Area, IReadOnlyDictionary<string, ClientRegionUrls> Urls);

public sealed record ClientRegionUrls(ClientServiceUrls Urls, IReadOnlyList<ClientWorld> Worlds);

public sealed record ClientWorld(int World, string Name);

public sealed record ClientServiceUrls
{
    [JsonPropertyName("HotUpdateUrl")]
    public required string HotUpdateUrl { get; init; }

    [JsonPropertyName("ServerUrl")]
    public required string ServerUrl { get; init; }

    [JsonPropertyName("AnnouncementUrl")]
    public required string AnnouncementUrl { get; init; }

    [JsonPropertyName("GachaRecordUrl")]
    public required string GachaRecordUrl { get; init; }
}

public sealed record NoDownloadVersion
{
    [JsonPropertyName("ver")]
    public required string Version { get; init; }

    [JsonPropertyName("audit")]
    public bool Audit => true;

    [JsonPropertyName("hot_update")]
    public bool HotUpdate => false;

    [JsonPropertyName("addr")]
    public required string Address { get; init; }

    [JsonPropertyName("totalsize")]
    public long TotalSize => 0;

    [JsonPropertyName("fileinfo")]
    public object[] FileInfo => [];

    [JsonPropertyName("zipinfo")]
    public object[] ZipInfo => [];
}
