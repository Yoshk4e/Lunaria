using System.Text.Json.Serialization;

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
    public StaminaType StaminaType { get; init; }
    public uint StaminaCost { get; init; }

    [JsonIgnore]
    public CollectionLiquidRestore? LiquidRestore => LiquidValue is [>= 1 and <= 7 and var element, > 0 and var amount]
        ? new((int)element, amount)
        : null;
}

public readonly record struct CollectionLiquidRestore(int Element, uint Amount);

public enum StaminaType
{
    None = 0,
    Common = 1,
    IntelCenter = 2
}
