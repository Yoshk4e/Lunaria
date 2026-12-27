namespace Lunaria.Game.Resources.Tables;

[GameTable("P_CumulativeSignGiftTable.json", Root = "P_CumulativeSignGiftTable")]
public sealed record PCumulativeSignGiftTable : TableRow
{
    public uint Id { get; init; }
    public string OnShelfTime { get; init; } = "";
    public string PurchaseEndTime { get; init; } = "";
    public string TakeDownTime { get; init; } = "";
    public uint Invalid { get; init; }
}

[GameTable("P_CumulativeSignGiftRewardTable.json", Root = "P_CumulativeSignGiftRewardTable")]
public sealed record PCumulativeSignGiftRewardTable : TableRow
{
    public uint Id { get; init; }
    public uint GiftId { get; init; }
    public uint Day { get; init; }
    public List<string> Items { get; init; } = [];
}
