namespace Lunaria.Game.Resources.Tables;

/// <summary>Each award rolls its Probability independently as a percentage.</summary>
[GameTable("S_WantedPosterAwardTable.json", Root = "S_WantedPosterAwardTable")]
public record SWantedPosterAwardTable : TableRow
{
    public uint Id { get; init; }
    public uint Probability { get; init; }
    public EWantedAwardType Behavior { get; init; }
    public WantedAwardRule Rule { get; init; } = new();
    public WantedRuleEvidence Evidence { get; init; }
    public string Basis { get; init; } = "";
}

public enum WantedRuleEvidence
{
    Inferred = 1,
    RecoveredDescription = 2
}
