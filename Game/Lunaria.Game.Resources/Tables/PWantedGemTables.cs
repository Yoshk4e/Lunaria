namespace Lunaria.Game.Resources.Tables;

public enum WantedGemForm : uint
{
    Base = 1,
    Reshaped = 2,
    Reformed = 3
}

public enum WantedGemTeamLimit : uint
{
    None,
    AnyMember,
    MainCharacter
}

[GameTable("P_WPGem.json", Root = "P_WPGem")]
public record PWPGem : TableRow
{
    public uint Id { get; init; }
    public WantedGemForm ModeType { get; init; }
    public List<uint> GemSource { get; init; } = [];
    public uint GemLevelDefault { get; init; }
    public uint GemLevelMax { get; init; }
    public List<uint> GemTag { get; init; } = [];
    public List<uint> GemAffixId { get; init; } = [];
    public WantedGemTeamLimit TeamLimitType { get; init; }
    public List<uint> TeamLimitParam { get; init; } = [];
    public uint RecycleToPool { get; init; }
    public uint LockType { get; init; }
    public uint LockParam { get; init; }
}

[GameTable("P_WPGemPool.json", Root = "P_WPGemPool")]
public record PWPGemPool : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public uint GemId { get; init; }
    public uint Weight { get; init; }
}

[GameTable("P_WPGemRecommend.json", Root = "P_WPGemRecommend")]
public record PWPGemRecommend : TableRow
{
    public uint Id { get; init; }
    public uint Character { get; init; }
    public uint Type { get; init; }
    public uint Priority { get; init; }
    public List<uint> RecommendGem { get; init; } = [];
    public List<uint> RecommendTag { get; init; } = [];
}
