namespace Lunaria.Game.Resources.Tables;

/// <summary>Systems without a feature row retain their C_SystemIDTable default.</summary>
[GameTable("P_UnlockFeatureTable.json", Root = "P_UnlockFeatureTable")]
public record PUnlockFeatureTable : TableRow
{
    public uint Id { get; init; }
    public uint ClientSystemType { get; init; }
    public bool NeedRedDot { get; init; }
    public GlobalEventSub SubType1 { get; init; }
    public ulong NeedCount1 { get; init; }
    public List<string> Args1 { get; init; } = [];
    public GlobalEventSub SubType2 { get; init; }
    public ulong NeedCount2 { get; init; }
    public List<string> Args2 { get; init; } = [];
    public GlobalEventSub SubType3 { get; init; }
    public ulong NeedCount3 { get; init; }
    public List<string> Args3 { get; init; } = [];
}
