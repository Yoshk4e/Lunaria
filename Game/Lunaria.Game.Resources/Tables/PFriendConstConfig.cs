using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

[JsonConverter(typeof(JsonStringEnumConverter<FriendConstant>))]
public enum FriendConstant
{
    MaxFriendCount,
    MaxFriendApplyCount,
    FriendApplyExpireDuration,
    MaxBlacklistCount,
    RecommendFriendCount,
    RecommendRefreshCD,
    RecommendRepeatCD,
    RemarkNameLength,
    FilterFriendKeywordLength,
    SearchFriendKeywordLength,
    PSMaxFriendCount,
    PSMaxBlacklistCount,
    PSFriendRequestPageSize,
    PSFriendDisplayPageSize,
    PSBlacklistRequestPageSize,
    PSBlacklistDisplayPageSize,
    PSListSyncOnBlacklistChanged
}

[GameTable("P_FriendConstConfig.json", Root = "P_FriendConstConfig")]
public sealed record PFriendConstConfig : TableRow
{
    public uint Id { get; init; }
    public FriendConstant Key { get; init; }
    public string Value { get; init; } = "";
}
