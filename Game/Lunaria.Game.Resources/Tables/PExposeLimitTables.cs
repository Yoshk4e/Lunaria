namespace Lunaria.Game.Resources.Tables;

[GameTable("P_LineMonsterLimitData.json", Root = "P_LineMonsterLimitData")]
public sealed record PLineMonsterLimitData : TableRow
{
    public ulong Id { get; init; }
    public uint MapCfgId { get; init; }
    public uint LimitCount { get; init; }
}

[GameTable("P_RegionMonsterLimitData.json", Root = "P_RegionMonsterLimitData")]
public sealed record PRegionMonsterLimitData : TableRow
{
    public ulong Id { get; init; }
    public uint MapCfgId { get; init; }
    public uint LimitCount { get; init; }
}
