namespace Lunaria.Game.Resources.Tables;

public enum WantedGemForm : uint
{
    Base = 1,
    Reshaped = 2,
    Reformed = 3
}

public enum WantedTeamLimit : uint
{
    None,
    AnyMember,
    MainCharacter
}

public static class WantedTeamLimits
{
    /// <param name="limit">Who has to be in the team.</param>
    /// <param name="allowed">The characters that satisfy the limit.</param>
    /// <param name="team">The characters of the run, the main one first.</param>
    public static bool Allows(this WantedTeamLimit limit, IReadOnlyCollection<uint> allowed, IReadOnlyList<uint> team) => limit switch {
        WantedTeamLimit.None => true,
        WantedTeamLimit.AnyMember => team.Any(allowed.Contains),
        WantedTeamLimit.MainCharacter => team.Count > 0 && allowed.Contains(team[0]),
        _ => false
    };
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
    public WantedTeamLimit TeamLimitType { get; init; }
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
