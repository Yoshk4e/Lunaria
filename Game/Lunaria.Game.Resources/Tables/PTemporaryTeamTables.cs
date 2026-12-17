namespace Lunaria.Game.Resources.Tables;

[GameTable("P_TmpCharacterTable.json", Root = "P_TmpCharacterTable")]
public sealed record PTmpCharacterTable : TableRow
{
    public uint Id { get; init; }
    public uint CharacterId { get; init; }
    public int GenderAdaptiveType { get; init; }
    public uint TrainingGroupId { get; init; }
    public List<uint> Affixes { get; init; } = [];
    public uint ShowId { get; init; }
    public uint SkinId { get; init; }
}

[GameTable("P_TmpTrainingGroupTable.json", Root = "P_TmpTrainingGroupTable")]
public sealed record PTmpTrainingGroupTable : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public uint WorldLevel { get; init; }
    public uint Level { get; init; }
    public uint TalentDataId { get; init; }
    public uint MotiveDataId { get; init; }
    public uint MainEquipmentDataId { get; init; }
    public uint SubEquipmentId1 { get; init; }
    public uint SubEquipmentId2 { get; init; }
    public uint SubEquipmentId3 { get; init; }
    public uint SubEquipmentId4 { get; init; }
    public TmpCharacterConstellationType ConstellationType { get; init; }
    public uint Constellation { get; init; }
    public uint HpRate { get; init; }
}

[GameTable("P_TmpTalentTable.json", Root = "P_TmpTalentTable")]
public sealed record PTmpTalentTable : TableRow
{
    public uint Id { get; init; }
    public uint DataId { get; init; }
    public uint NodeId { get; init; }
    public uint Level { get; init; }
}

[GameTable("P_TmpMotiveTable.json", Root = "P_TmpMotiveTable")]
public sealed record PTmpMotiveTable : TableRow
{
    public uint Id { get; init; }
    public uint MotiveId { get; init; }
    public uint Level { get; init; }
    public uint Refine { get; init; }
}

public abstract record TemporaryEquipmentRow : TableRow
{
    public uint Id { get; init; }
    public uint EquipmentId { get; init; }
    public List<uint> RefineLevel { get; init; } = [];
}

[GameTable("P_TmpMainEquipmentTable.json", Root = "P_TmpMainEquipmentTable")]
public sealed record PTmpMainEquipmentTable : TemporaryEquipmentRow
{
    public List<uint> EnchantId { get; init; } = [];
    public List<uint> EnchantLevel { get; init; } = [];
}

[GameTable("P_TmpSubEquipmentTable.json", Root = "P_TmpSubEquipmentTable")]
public sealed record PTmpSubEquipmentTable : TemporaryEquipmentRow;

[GameTable("P_MapTeamTable.json", Root = "P_MapTeamTable")]
public sealed record PMapTeamTable : TableRow
{
    public uint Id { get; init; }
    public uint InitTmpTeam { get; init; }
    public uint TaskType { get; init; }
    public List<string> StepTmpTeam { get; init; } = [];
}
