using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

[GameTable("P_BlindBoxTable.json", Root = "P_BlindBoxTable")]
public sealed record PBlindBoxTable : TableRow
{
    public uint Id { get; init; }
    public uint BlindBoxId { get; init; }
    public uint ActivityId { get; init; }
    public uint PullCount { get; init; }
    public List<uint> CoinCosts { get; init; } = [];
}

[GameTable("P_BlindBoxDropTable.json", Root = "P_BlindBoxDropTable")]
public sealed record PBlindBoxDropTable : TableRow
{
    public uint Id { get; init; }
    public uint BlindBoxId { get; init; }
    public uint ItemId { get; init; }
    public uint ItemCount { get; init; }
    public List<uint> PullWeights { get; init; } = [];
}

[JsonConverter(typeof(JsonStringEnumConverter<BlindBoxConstant>))]
public enum BlindBoxConstant
{
    BlindBoxMoneyId
}

[GameTable("P_BlindBoxConstTable.json", Root = "P_BlindBoxConstTable")]
public sealed record PBlindBoxConstTable : TableRow
{
    public uint Id { get; init; }
    public BlindBoxConstant Key { get; init; }
    public string Value { get; init; } = "";
}
