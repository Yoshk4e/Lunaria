namespace Lunaria.Game.Resources.Tables;

[GameTable("P_DecomposeItemTable.json", Root = "P_DecomposeItemTable")]
public sealed record PDecomposeItemTable : TableRow
{
    public uint Id { get; init; }
    public List<string> Items { get; init; } = [];
}

public abstract record ItemExchangeRow : TableRow
{
    public uint Id { get; init; }
    public uint DestItemId { get; init; }
    public uint DestItemCount { get; init; }
    public uint NeedItemId { get; init; }
    public uint NeedItemCount { get; init; }
}

[GameTable("P_ExchangeTable.json", Root = "P_ExchangeTable")]
public sealed record PExchangeTable : ItemExchangeRow
{
    public uint Priority { get; init; }
}

[GameTable("P_ExchangeChargeTable.json", Root = "P_ExchangeChargeTable")]
public sealed record PExchangeChargeTable : ItemExchangeRow;
