namespace Lunaria.Game.Resources.Tables;

public enum HouseType
{
    Central = 1,
    Surround = 2,
    Landmark = 3,
    Intel = 4,
    Interior = 5
}

public enum HouseCommType
{
    DiscoveryDistance = 1,
    MaxSystemLevel = 2,
    IncomeClaimCooldown = 3,
    IncomeLimitSeconds = 4,
    MaxShopMemberLevel = 5,
    FreeShopRefreshes = 6,
    ShopExperienceCoefficient = 7,
    TradeTimeout = 8
}

public enum HouseTargetType
{
    Fame = 1,
    Positive = 2,
    Passenger = 3,
    Money = 4,
    TotalSettle = 5,
    DispatchCharacter = 6,
    Revenue = 7,
    RegionalPurchase = 8,
    TaskFinish = 9,
    SettleHouse = 10,
    TotalEnter = 11,
    EnterCharacter = 12,
    DispatchHouse = 13,
    BuyHouse = 14,
    UpgradeHouse = 15
}

public enum HouseComparison
{
    Equal = 1,
    Greater = 2,
    GreaterEqual = 3,
    Less = 4,
    LessEqual = 5
}

[GameTable("P_HouseTable.json", Root = "P_HouseTable")]
public record PHouseTable : TableRow
{
    public uint Id { get; init; }
    public HouseType HouseType { get; init; }
    public uint LevelGroup { get; init; }
    public uint BaseIncome { get; init; }
    public uint PriceMoneyType { get; init; }
    public uint Price { get; init; }
    public List<uint> SurroundId { get; init; } = [];
    public bool UnlockByRange { get; init; }
    public uint UnlockTaskId { get; init; }
    public List<uint> AttrRequired { get; init; } = [];
    public List<uint> Attribute { get; init; } = [];
    public ulong MapId { get; init; }
    public uint BasicOutput { get; init; }
    public uint Slot1CountLevel { get; init; }
    public uint Slot2CountLevel { get; init; }
    public int IntelBuildType { get; init; }
    public bool DefaultUnlock { get; init; }
    public uint UnlockCondition { get; init; }
}

[GameTable("C_HouseTable.json", Root = "C_HouseTable")]
public record CHouseTable : TableRow
{
    public uint Id { get; init; }
    public uint ConditionId { get; init; }
    public uint SequenceId { get; init; }
}

[GameTable("C_HouseBlock.json", Root = "C_HouseBlock")]
public record CHouseBlock : TableRow
{
    public uint Id { get; init; }
    public uint ZoneId { get; init; }
    public List<uint> HouseGroup { get; init; } = [];
}

[GameTable("C_HouseZone.json", Root = "C_HouseZone")]
public record CHouseZone : TableRow
{
    public uint Id { get; init; }
    public ulong MapId { get; init; }
}

[GameTable("P_HouseLevelTable.json", Root = "P_HouseLevelTable")]
public record PHouseLevelTable : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public uint Level { get; init; }
    public uint UpgradeCost { get; init; }
    public uint BaseIncome { get; init; }
    public List<uint> Attribute { get; init; } = [];
    public uint RequiredLevel { get; init; }
    public List<uint> NeedAttribute { get; init; } = [];
}

[GameTable("P_HouseGradeTable.json", Root = "P_HouseGradeTable")]
public record PHouseGradeTable : TableRow
{
    public uint Id { get; init; }
    public uint HouseExp { get; init; }
    public uint DispatchLimit { get; init; }
}

[GameTable("P_HouseCommTable.json", Root = "P_HouseCommTable")]
public record PHouseCommTable : TableRow
{
    public uint Id { get; init; }
    public HouseCommType Key { get; init; }
    public uint Value { get; init; }
}

[GameTable("P_HouseGroupTable.json", Root = "P_HouseGroupTable")]
public record PHouseGroupTable : TableRow
{
    public uint Id { get; init; }
    public List<string> ItemReward { get; init; } = [];
    public List<uint> AttributeReward { get; init; } = [];
    public uint FindHouse { get; init; }
    public uint TaskId { get; init; }
}

[GameTable("P_HouseTargetTable.json", Root = "P_HouseTargetTable")]
public record PHouseTargetTable : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public HouseTargetType TargetType { get; init; }
    public HouseComparison CompareType { get; init; }
    public uint TargetParam { get; init; }
    public ulong CondParam { get; init; }
}
