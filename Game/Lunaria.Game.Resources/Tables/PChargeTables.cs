namespace Lunaria.Game.Resources.Tables;

[GameTable("P_ChargeTable.json", Root = "P_ChargeTable")]
public record PChargeTable : TableRow
{
    public uint Id { get; init; }
    public ChargeType ChargeType { get; init; }
    public uint SubId { get; init; }
    public uint PriceTier { get; init; }
    public uint RefundDeduct { get; init; }
}

[GameTable("P_NewChargeMoneyTable.json", Root = "P_NewChargeMoneyTable")]
public record PNewChargeMoneyTable : TableRow
{
    public uint Id { get; init; }
    public uint ItemId { get; init; }
    public uint BaseNum { get; init; }
    public uint DoubleBonusNum { get; init; }
    public uint BonusNum { get; init; }
}

public enum ChargeType
{
    Recommended = 1,
    ChargeMoney = 2,
    StoreGift = 3,
    StoreItem = 4,
    MonthCard = 5,
    BigMonthCard = 6,
    CumulativeSignGift = 7,
    CumulativePurchaseReward = 8,
    RecommendGift = 9
}

[GameTable("P_MonthCardTable.json", Root = "P_MonthCardTable")]
public record PMonthCardTable : TableRow
{
    public uint Id { get; init; }
    public uint ChargeDays { get; init; }
    public uint DaysUplimit { get; init; }
    public List<string> OnceRewards { get; init; } = [];
    public List<string> DailyRewards { get; init; } = [];
    public uint RemindMail3 { get; init; }
    public uint RemindMail1 { get; init; }
    public uint ExpiredEmail { get; init; }
}
