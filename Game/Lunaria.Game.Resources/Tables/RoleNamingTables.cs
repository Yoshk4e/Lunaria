namespace Lunaria.Game.Resources.Tables;

[GameTable("C_CreateRoleConfig.json", Root = "C_CreateRoleConfig")]
public sealed record CCreateRoleConfig : TableRow
{
    public uint Id { get; init; }
    public CreateRoleConstant Key { get; init; }
    public string Value { get; init; } = "";
}

public abstract record CodePointRange : TableRow
{
    public uint Id { get; init; }
    public uint CodePointBegin { get; init; }
    public uint CodePointEnd { get; init; }

    public bool Contains(int value) => value >= CodePointBegin && value <= CodePointEnd;
}

[GameTable("P_ValidCodePointTable.json", Root = "P_ValidCodePointTable")]
public sealed record PValidCodePointTable : CodePointRange
{
    public uint CharLength { get; init; }
}

[GameTable("P_NumberCodePointTable.json", Root = "P_NumberCodePointTable")]
public sealed record PNumberCodePointTable : CodePointRange;
