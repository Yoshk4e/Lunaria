namespace Lunaria.Game.Resources.Tables;

public abstract record WantedBattleAwardRow : TableRow
{
    public uint Id { get; init; }
    public uint Group { get; init; }
    public uint Count { get; init; }
    public List<uint> Award { get; init; } = [];
}

[GameTable("P_WPAwardGroup.json", Root = "P_WPAwardGroup")]
public sealed record PWPAwardGroup : WantedBattleAwardRow;

[GameTable("P_WPZombieContent.json", Root = "P_WPZombieContent")]
public sealed record PWPZombieContent : WantedBattleAwardRow;
