using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

public enum BigMonthCardEventPeriod
{
    Daily = 1,
    Weekly = 2,
    Period = 3
}

[JsonConverter(typeof(JsonStringEnumConverter<BigMonthCardConstant>))]
public enum BigMonthCardConstant
{
    BuyLevelItemID,
    BuyLevelItemCount,
    HighValueItemShowList,
    WeeklyEventExpLimit,
    BugHighGradeLevelAdd,
    CirclePeriod,
    RecommendBuyLevel,
    ResendRewardEmail
}

[GameTable("P_BigMonthCardPeriodTable.json", Root = "P_BigMonthCardPeriodTable")]
public sealed record PBigMonthCardPeriodTable : TableRow
{
    public uint Id { get; init; }
    public string StartTime { get; init; } = "";
    public string EndTime { get; init; } = "";
    public uint TimeType { get; init; }
    public string BuyEndTime { get; init; } = "";
    public uint LowChargeId { get; init; }
    public uint HighChargeId { get; init; }
    public uint UpgradeChargeId { get; init; }
    public List<uint> HighChargeAwardList { get; init; } = [];
    public List<uint> HighChargeAwardCount { get; init; } = [];
}

public abstract record BigMonthCardLevelRow : TableRow
{
    public uint Id { get; init; }
    public uint NeedExp { get; init; }
    public List<uint> FreeAwardList { get; init; } = [];
    public List<uint> FreeAwardCount { get; init; } = [];
    public List<uint> ChargeAwardList { get; init; } = [];
    public List<uint> ChargeAwardCount { get; init; } = [];
}

[GameTable("P_BigMonthCardLevelTable_1.json", Root = "P_BigMonthCardLevelTable_1")]
public sealed record PBigMonthCardLevelTable1 : BigMonthCardLevelRow;

[GameTable("P_BigMonthCardLevelTable_2.json", Root = "P_BigMonthCardLevelTable_2")]
public sealed record PBigMonthCardLevelTable2 : BigMonthCardLevelRow;

[GameTable("P_BigMonthCardLevelTable_3.json", Root = "P_BigMonthCardLevelTable_3")]
public sealed record PBigMonthCardLevelTable3 : BigMonthCardLevelRow;

public abstract record BigMonthCardEventRow : TableRow
{
    public uint Id { get; init; }
    public BigMonthCardEventPeriod EventPeriod { get; init; }
    public GlobalEventSub SubType { get; init; }
    public uint NeedCount { get; init; }
    public List<string> Args { get; init; } = [];
    public uint AddExp { get; init; }
    public bool IsChargeShow { get; init; }
    public uint PreCondition { get; init; }
    public uint JumpId { get; init; }
    public uint SortWeight { get; init; }
}

[GameTable("P_BigMonthCardEventTable_1.json", Root = "P_BigMonthCardEventTable_1")]
public sealed record PBigMonthCardEventTable1 : BigMonthCardEventRow;

[GameTable("P_BigMonthCardEventTable_2.json", Root = "P_BigMonthCardEventTable_2")]
public sealed record PBigMonthCardEventTable2 : BigMonthCardEventRow;

[GameTable("P_BigMonthCardEventTable_3.json", Root = "P_BigMonthCardEventTable_3")]
public sealed record PBigMonthCardEventTable3 : BigMonthCardEventRow;

[GameTable("P_BigMonthCardConstConfig.json", Root = "P_BigMonthCardConstConfig")]
public sealed record PBigMonthCardConstConfig : TableRow
{
    public uint Id { get; init; }
    public BigMonthCardConstant Key { get; init; }
    public string Value { get; init; } = "";
}

public enum PurchaseRewardKey
{
    StartTime = 1,
    EndTime = 2,
    Items = 3
}

[GameTable("P_PurchaseRewardConfig.json", Root = "P_PurchaseRewardConfig")]
public sealed record PPurchaseRewardConfig : TableRow
{
    public uint Id { get; init; }
    public PurchaseRewardKey Kye { get; init; }
    public List<string> Value { get; init; } = [];
}
