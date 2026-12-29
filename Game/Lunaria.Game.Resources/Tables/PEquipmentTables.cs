namespace Lunaria.Game.Resources.Tables;

public readonly record struct EquipmentAttribute(string Name, int Value);

public abstract record EquipmentAttributeRow : TableRow
{
    public uint Id { get; init; }
    public string MainAttributeType1 { get; init; } = "";
    public int MainAttributeValue1 { get; init; }
    public string MainAttributeType2 { get; init; } = "";
    public int MainAttributeValue2 { get; init; }
    public string SubAttributeType1 { get; init; } = "";
    public int SubAttributeBaseValue1 { get; init; }
    public string SubAttributeType2 { get; init; } = "";
    public int SubAttributeBaseValue2 { get; init; }
    public string SubAttributeType3 { get; init; } = "";
    public int SubAttributeBaseValue3 { get; init; }
    public List<uint> SubAttributeRefineId { get; init; } = [];
    public EquipmentAttribute[] MainAttributes => [new(MainAttributeType1, MainAttributeValue1), new(MainAttributeType2, MainAttributeValue2)];
    public EquipmentAttribute[] SubAttributes => [new(SubAttributeType1, SubAttributeBaseValue1), new(SubAttributeType2, SubAttributeBaseValue2), new(SubAttributeType3, SubAttributeBaseValue3)];
}

[GameTable("P_MainEquipmentTable.json", Root = "P_MainEquipmentTable")]
public sealed record PMainEquipmentTable : EquipmentAttributeRow
{
    public uint EquipmentLevel { get; init; }
    public string AffixAttributeType { get; init; } = "";
    public int AffixAttributeValue { get; init; }
    public List<string> DecomposeItems { get; init; } = [];
    public List<uint> EnchantPools { get; init; } = [];
}

[GameTable("P_SubEquipmentTable.json", Root = "P_SubEquipmentTable")]
public sealed record PSubEquipmentTable : TableRow
{
    public uint Id { get; init; }
    public uint Slot { get; init; }
    public uint EquipmentLevel { get; init; }
    public uint AttributeGroupId { get; init; }
    public uint SuitId { get; init; }
    public List<string> DecomposeItems { get; init; } = [];
}

[GameTable("P_MainEquipmentEnchantPoolTable.json", Root = "P_MainEquipmentEnchantPoolTable")]
public sealed record PMainEquipmentEnchantPoolTable : TableRow
{
    public uint Id { get; init; }
    public uint PoolId { get; init; }
    public uint EnchantId { get; init; }
    public bool Effective { get; init; }
    public uint Weight { get; init; }
}

[GameTable("P_MainEquipmentEnchantRandTable.json", Root = "P_MainEquipmentEnchantRandTable")]
public sealed record PMainEquipmentEnchantRandTable : TableRow
{
    public uint Id { get; init; }
    public EquipmentEnchantPoolType PoolType { get; init; }
    public uint PoolId { get; init; }
    public uint Weight { get; init; }
}

[GameTable("P_SubEquipmentAttrGroupTable.json", Root = "P_SubEquipmentAttrGroupTable")]
public sealed record PSubEquipmentAttrGroupTable : EquipmentAttributeRow
{
    public List<uint> MainAttributeScaleId { get; init; } = [];
}

[GameTable("P_MainEquipmentRefineTable.json", Root = "P_MainEquipmentRefineTable")]
public sealed record PMainEquipmentRefineTable : TableRow
{
    public uint Id { get; init; }
    public uint RefineId { get; init; }
    public uint SubAttributeLevel { get; init; }
    public uint SubAttributeScale { get; init; }
}

[GameTable("P_SubEquipmentAttrScaleTable.json", Root = "P_SubEquipmentAttrScaleTable")]
public sealed record PSubEquipmentAttrScaleTable : TableRow
{
    public uint Id { get; init; }
    public uint ScaleId { get; init; }
    public uint Rare { get; init; }
    public uint EquipmentLevel { get; init; }
    public uint AttributeScale { get; init; }
}

[GameTable("P_MainEquipmentEnchantTable.json", Root = "P_MainEquipmentEnchantTable")]
public sealed record PMainEquipmentEnchantTable : TableRow
{
    public uint Id { get; init; }
    public uint UpgradeId { get; init; }
    public List<string> AttributeType { get; init; } = [];
    public List<int> AttributeValue { get; init; } = [];
    public List<uint> SkillType { get; init; } = [];
    public List<uint> SkillLevel { get; init; } = [];
}

[GameTable("P_MainEquipmentEnchantLvTable.json", Root = "P_MainEquipmentEnchantLvTable")]
public sealed record PMainEquipmentEnchantLvTable : TableRow
{
    public uint Id { get; init; }
    public uint UpgradeId { get; init; }
    public uint Level { get; init; }
    public uint Factor { get; init; }
}

[GameTable("P_SubEquipmentSuitTable.json", Root = "P_SubEquipmentSuitTable")]
public sealed record PSubEquipmentSuitTable : TableRow
{
    public uint Id { get; init; }
    public List<uint> PieceCount { get; init; } = [];
    public List<uint> AffixId { get; init; } = [];
    public List<string> AttributeType { get; init; } = [];
    public List<int> AttributeValue { get; init; } = [];
}

[GameTable("P_EquipmentConstConfig.json", Root = "P_EquipmentConstConfig")]
public sealed record PEquipmentConstConfig : TableRow
{
    public uint Id { get; init; }
    public EquipmentConstant Key { get; init; }
    public uint Value { get; init; }
}
