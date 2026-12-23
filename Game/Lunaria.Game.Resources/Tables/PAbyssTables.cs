namespace Lunaria.Game.Resources.Tables;

[GameTable("P_AbyssTable.json", Root = "P_AbyssTable")]
public sealed record PAbyssTable : TableRow
{
    public uint Id { get; init; }
    public uint Condition { get; init; }
    public string StartTime { get; init; } = "";
    public uint StartTimeType { get; init; }
    public string EndTime { get; init; } = "";
    public uint EndTimeType { get; init; }
}

[GameTable("P_AbyssLayerTable.json", Root = "P_AbyssLayerTable")]
public sealed record PAbyssLayerTable : TableRow
{
    public uint Id { get; init; }
    public uint AbyssId { get; init; }
    public uint LayerIndex { get; init; }
    public List<uint> RoomId { get; init; } = [];
    public List<uint> TargetTasks { get; init; } = [];
    public ulong MapId { get; init; }
    public uint DungeonTime { get; init; }
}

[GameTable("P_AbyssRoomTable.json", Root = "P_AbyssRoomTable")]
public sealed record PAbyssRoomTable : TableRow
{
    public uint Id { get; init; }
    public uint BattleId { get; init; }
    public uint AffixId { get; init; }
    public uint AttributeId { get; init; }
    public uint MonsterLevelId { get; init; }
    public uint Hp { get; init; }
    public uint Energy { get; init; }
    public uint SwitchSkill { get; init; }
}

[GameTable("P_AbyssRewardTable.json", Root = "P_AbyssRewardTable")]
public sealed record PAbyssRewardTable : TableRow
{
    public uint Id { get; init; }
    public uint AbyssId { get; init; }
    public uint Star { get; init; }
    public uint Drop { get; init; }
}

public enum AbyssTargetType
{
    TimeLimit = 1
}

[GameTable("P_AbyssTargetTaskTable.json", Root = "P_AbyssTargetTaskTable")]
public sealed record PAbyssTargetTaskTable : TableRow
{
    public uint Id { get; init; }
    public AbyssTargetType TaskType { get; init; }
    public uint CostTime { get; init; }
}
