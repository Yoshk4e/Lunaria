namespace Lunaria.Game.Resources.Tables;

public enum SilverCreatureConstant : uint
{
    MaxInstituteLevel = 1,
    CurInstituteId = 1001
}

[GameTable("P_SilverCreatureCommon.json", Root = "P_SilverCreatureCommon")]
public sealed record PSilverCreatureCommon : TableRow
{
    public uint Id { get; init; }
    public SilverCreatureConstant Key { get; init; }
    public uint Value { get; init; }
}

[GameTable("P_SilverCreatureInstituteLevel.json", Root = "P_SilverCreatureInstituteLevel")]
public sealed record PSilverCreatureInstituteLevel : TableRow
{
    public uint Id { get; init; }
    public uint InstituteId { get; init; }
    public uint Level { get; init; }
    public uint Exp { get; init; }
    public List<string> Reward { get; init; } = [];
}
