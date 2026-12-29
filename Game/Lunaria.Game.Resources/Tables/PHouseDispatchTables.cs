namespace Lunaria.Game.Resources.Tables;

public enum IntelConstant
{
    RiskRecoverTime = 1,
    RiskCapacity = 2,
    InitialRisk = 3,
    RiskLimit = 4,
    PoolCapacity = 5,
    AddRiskItem = 6,
    IncomeInterval = 7,
    CollectInterval = 8
}

public enum HouseEffectCondition
{
    BuildingCategory = 1,
    SpecificBuilding = 2,
    Occupancy = 3,
    Passive = 4
}

public enum HouseEffectTarget
{
    Attribute = 1,
    Money = 2,
    IntelRate = 3,
    Reward = 4,
    TradeRate = 5,
    FragmentRate = 6,
    TimedItemOutput = 7
}

[GameTable("P_HouseFragment.json", Root = "P_HouseFragment")]
public sealed record PHouseFragment : TableRow
{
    public uint Id { get; init; }
    public uint LimitNum { get; init; }
    public uint HouseId { get; init; }
    public uint ItemId { get; init; }
}

[GameTable("P_HouseDispatchTable.json", Root = "P_HouseDispatchTable")]
public record PHouseDispatchTable : TableRow
{
    public uint Id { get; init; }
    public uint SlotNum { get; init; }
    public uint DispatchTime { get; init; }
    public List<string> DispatchItem { get; init; } = [];
    public List<uint> DispatchAttribute { get; init; } = [];
    public List<string> DispatchIdentity { get; init; } = [];
    public List<string> DispatchElement { get; init; } = [];
    public List<string> FindHouseList { get; init; } = [];
    public List<string> FragmentId { get; init; } = [];
}

[GameTable("P_HouseDispatchEffectTable.json", Root = "P_HouseDispatchEffectTable")]
public record PHouseDispatchEffectTable : TableRow
{
    public uint Id { get; init; }
    public List<uint> Condition { get; init; } = [];
    public decimal MoneyIncreasePerMin { get; init; }
    public List<uint> AttributeIncrease { get; init; } = [];
    public List<string> Rewards { get; init; } = [];
}

[GameTable("P_HouseCharacterTable.json", Root = "P_HouseCharacterTable")]
public record PHouseCharacterTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public uint Level { get; init; }
    public List<uint> SkillIdList { get; init; } = [];
}

[GameTable("P_HouseGlobalEffectTable.json", Root = "P_HouseGlobalEffectTable")]
public record PHouseGlobalEffectTable : TableRow
{
    public uint Id { get; init; }
    public uint CharaId { get; init; }
    public HouseEffectCondition EffectType { get; init; }
    public HouseEffectTarget EffectTargetType { get; init; }
    public List<string> Condition { get; init; } = [];
    public List<string> EffectValue1 { get; init; } = [];
    public List<string> EffectValue2 { get; init; } = [];
    public List<string> EffectValue3 { get; init; } = [];
    public List<string> EffectValue4 { get; init; } = [];
    public List<string> EffectValue5 { get; init; } = [];
}

[GameTable("P_IntelCenterConfig.json", Root = "P_IntelCenterConfig")]
public record PIntelCenterConfig : TableRow
{
    public uint Id { get; init; }
    public IntelConstant Key { get; init; }
    public string Value { get; init; } = "";
}

[GameTable("P_IntelLevel.json", Root = "P_IntelLevel")]
public record PIntelLevel : TableRow
{
    public uint Id { get; init; }
    public uint IntelLevel { get; init; }
    public uint UpgradeCost { get; init; }
    public List<string> Reward { get; init; } = [];
}
