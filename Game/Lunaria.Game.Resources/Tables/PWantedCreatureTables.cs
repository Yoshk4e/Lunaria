namespace Lunaria.Game.Resources.Tables;

[GameTable("P_WPCreatureLevelTable.json", Root = "P_WPCreatureLevelTable")]
public sealed record PWPCreatureLevelTable : TableRow
{
    public uint Id { get; init; }
    public uint SilverCreatureId { get; init; }
    public uint WantedPosterEntryId { get; init; }
    public uint Level { get; init; }
}

[GameTable("P_WPCreatureFightAttrTable.json", Root = "P_WPCreatureFightAttrTable")]
public sealed record PWPCreatureFightAttrTable : TableRow
{
    public long Id { get; init; }
    public uint SilverCreatureId { get; init; }
    public uint Quality { get; init; }
    public uint Level { get; init; }
    public int Maxhp { get; init; }
    public int Atk { get; init; }
    public int Def { get; init; }
    public int AtkSlashSpec { get; init; }
    public int AtkStrikeSpec { get; init; }
    public int AtkPierceSpec { get; init; }
    public int AtkFireSpec { get; init; }
    public int AtkIceSpec { get; init; }
    public int AtkThunderSpec { get; init; }
    public int AtkGravitySpec { get; init; }
    public int AtkRadiationSpec { get; init; }
    public int AtkBurstSpec { get; init; }
    public int AtkCriticalChance { get; init; }
    public int AtkCriticalDamage { get; init; }
    public int AtkHealAddRate { get; init; }
}
