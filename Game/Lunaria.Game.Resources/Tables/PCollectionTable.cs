namespace Lunaria.Game.Resources.Tables;

[GameTable("P_CollectionTable.json", Root = "P_CollectionTable")]
public record PCollectionTable : TableRow
{
    public uint Id { get; init; }
    public int CollectionType { get; init; }
    public uint Uuid { get; init; }
    public List<uint> DropId { get; init; } = [];
    public uint CollectionDropId { get; init; }
    public uint DropCoreCollectionId { get; init; }
    public uint RefreshConfigId { get; init; }
    public uint RewardLimitId { get; init; }
    public bool AutoDestroy { get; init; }
    public float Angle { get; init; }
    public float Radius { get; init; }
    public uint RadarId { get; init; }
    public bool WantedPosterUsed { get; init; }
    public uint AutoCollectTime { get; init; }
    public List<uint> LiquidValue { get; init; } = [];
    public List<uint> HealthTeamValue { get; init; } = [];
    public uint HealthCurValue { get; init; }
    public CollectionStaminaType StaminaType { get; init; }
    public uint StaminaCost { get; init; }
}

public enum CollectionStaminaType
{
    None = 0,
    Common = 1,
    IntelCenter = 2
}
