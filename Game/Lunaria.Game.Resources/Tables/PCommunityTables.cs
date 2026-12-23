using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

[GameTable("C_GameplayEntryTable.json", Root = "C_GameplayEntryTable")]
public sealed record CGameplayEntryTable : TableRow
{
    public uint Id { get; init; }
}

[GameTable("P_FollowChannelTable.json", Root = "P_FollowChannelTable")]
public sealed record PFollowChannelTable : TableRow
{
    public uint Id { get; init; }
    public bool BEnable { get; init; }
}

[GameTable("P_FollowAwardTable.json", Root = "P_FollowAwardTable")]
public sealed record PFollowAwardTable : TableRow
{
    public uint Id { get; init; }
    public uint DropId { get; init; }
}

[GameTable("P_Newspaper_Message.json", Root = "P_Newspaper_Message")]
public sealed record PNewspaperMessage : TableRow
{
    public uint Id { get; init; }
    public List<ulong> TaskFinish { get; init; } = [];
    public List<ulong> TaskStepFinish { get; init; } = [];
}

[GameTable("C_Newspaper_Message.json", Root = "C_Newspaper_Message")]
public sealed record CNewspaperMessage : TableRow
{
    public uint Id { get; init; }
    public List<uint> Tags { get; init; } = [];
}

[GameTable("C_Newspaper_PublishFeedback.json", Root = "C_Newspaper_PublishFeedback")]
public sealed record CNewspaperPublishFeedback : TableRow
{
    public uint Id { get; init; }
    public uint Tag { get; init; }
    public uint Weight { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<NewspaperConstant>))]
public enum NewspaperConstant
{
    RefreshDuration,
    StartDate,
    SlotCount,
    RewardId
}

[GameTable("P_Newspaper_Const.json", Root = "P_Newspaper_Const")]
public sealed record PNewspaperConst : TableRow
{
    public uint Id { get; init; }
    public NewspaperConstant Key { get; init; }
    public string Value { get; init; } = "";
}
