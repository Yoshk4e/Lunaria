namespace Lunaria.Game.Resources.Tables;

/// <summary>Attribute names use the client's enum names and Add/Multi suffixes.</summary>
[GameTable("P_OutsideBuffTable.json", Root = "P_OutsideBuffTable")]
public record POutsideBuffTable : TableRow
{
    public uint Id { get; init; }
    /// <summary>Duration in seconds, or -1 for no time limit.</summary>
    public int DurationTime { get; init; }
    /// <summary>Duration in battles, or -1 for no battle limit.</summary>
    public int DurationBattle { get; init; }
    public int EffectType { get; init; }
    /// <summary>BuffTargetType value 1 means the whole team.</summary>
    public int TargetType { get; init; }
    /// <summary>Buffs in the same group replace each other. Group 0 never conflicts.</summary>
    public uint MutexGroup { get; init; }
    public bool RefreshOnReuse { get; init; }
    public List<uint> EffectModuleType { get; init; } = [];
    public List<uint> DungeonType { get; init; } = [];
    public List<uint> TargetParams { get; init; } = [];
    public string ImmediateAttributeType1 { get; init; } = "";
    public int ImmediateAttributeValue1 { get; init; }
    public string ImmediateAttributeType2 { get; init; } = "";
    public int ImmediateAttributeValue2 { get; init; }
    public string TempAttributeType1 { get; init; } = "";
    public int TempAttributeValue1 { get; init; }
    public string TempAttributeType2 { get; init; } = "";
    public int TempAttributeValue2 { get; init; }
    public string TempAttributeType3 { get; init; } = "";
    public int TempAttributeValue3 { get; init; }
    public List<int> TemporaryLiquid { get; init; } = [];
}
