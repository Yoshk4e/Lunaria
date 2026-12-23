using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

[JsonConverter(typeof(JsonStringEnumConverter<ChatConstant>))]
public enum ChatConstant
{
    TextLengthLimit,
    InitialHistoryMessageCount,
    HistoryPageMessageCount,
    SendMessageCooldownSeconds,
    PullMessageCooldownSeconds
}

[GameTable("P_ChatConstConfig.json", Root = "P_ChatConstConfig")]
public sealed record PChatConstConfig : TableRow
{
    public uint Id { get; init; }
    public ChatConstant Key { get; init; }
    public string Value { get; init; } = "";
}

[GameTable("C_ChatEmojiTable.json", Root = "C_ChatEmojiTable")]
public sealed record CChatEmojiTable : TableRow
{
    public uint Id { get; init; }
    public uint PackId { get; init; }
}
