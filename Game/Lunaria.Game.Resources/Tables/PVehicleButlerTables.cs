namespace Lunaria.Game.Resources.Tables;

[GameTable("P_VehicleTable.json", Root = "P_VehicleTable")]
public sealed record PVehicleTable : TableRow
{
    public uint Id { get; init; }
    public uint PawnId { get; init; }
}

[GameTable("P_VehicleSkinTable.json", Root = "P_VehicleSkinTable")]
public sealed record PVehicleSkinTable : TableRow
{
    public uint Id { get; init; }
    public uint VehicleType { get; init; }
    public uint Sort { get; init; }
    public uint GoodsId { get; init; }
}

public enum ButlerSkillEffect
{
    GainItem = 1,
    WeeklyDungeon,
    TeleportToHouse,
    DungeonSweep,
    AddAttribute,
    IntelStaminaLimit,
    HorseRidingCostReduce,
    OverflowStaminaSave,
    ButlerAffinity,
    ButlerExp
}

[GameTable("P_HouseInteriorButlerTable.json", Root = "P_HouseInteriorButlerTable")]
public sealed record PHouseInteriorButlerTable : TableRow
{
    public uint Id { get; init; }
    public uint HouseId { get; init; }
    public List<uint> SkillGroupIdList { get; init; } = [];
    public List<uint> SkillGroupLevelCapList { get; init; } = [];
}

[GameTable("P_HouseInteriorButlerSkillTable.json", Root = "P_HouseInteriorButlerSkillTable")]
public sealed record PHouseInteriorButlerSkillTable : TableRow
{
    public uint Id { get; init; }
    public uint SkillGroup { get; init; }
    public uint SkillLevel { get; init; }
    public bool DefaultUnlock { get; init; }
    public List<string> Cost { get; init; } = [];
    public List<string> CostMoney { get; init; } = [];
    public GlobalEventSub SubType { get; init; }
    public ulong NeedCount { get; init; }
    public List<string> Args { get; init; } = [];
    public ButlerSkillEffect SkillEffectType { get; init; }
    public List<string> SkillEffectParam { get; init; } = [];
}

public enum HouseInteriorSizeType
{
    Small = 1,
    Medium,
    Large
}

[GameTable("P_HouseInteriorTable.json", Root = "P_HouseInteriorTable")]
public sealed record PHouseInteriorTable : TableRow
{
    public uint Id { get; init; }
    public uint HouseId { get; init; }
    public HouseInteriorSizeType SizeType { get; init; }
    public uint ResidentCount { get; init; }
    public uint ResidentIntimacyLevel { get; init; }
    public bool SameGender { get; init; }
}
