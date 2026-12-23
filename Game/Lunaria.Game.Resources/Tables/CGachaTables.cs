namespace Lunaria.Game.Resources.Tables;

[GameTable("C_GachaTable.json", Root = "C_GachaTable")]
public sealed record CGachaTable : TableRow
{
    public uint Id { get; init; }
    public GachaFamily GachaTypeShare { get; init; }
    public uint PoolType { get; init; }
    public uint RebateGroupId { get; init; }
    public uint JumpActivityId { get; init; }
    public List<uint> SsrCharacters { get; init; } = [];
    public List<uint> SsrMotives { get; init; } = [];
    public List<uint> SrCharacters { get; init; } = [];
    public List<uint> SrMotives { get; init; } = [];
    public List<uint> DetailSsrItems { get; init; } = [];
    public List<uint> DetailSrItems { get; init; } = [];
    public List<uint> DetailRItems { get; init; } = [];
}

[GameTable("C_GachaRebateTable.json", Root = "C_GachaRebateTable")]
public sealed record CGachaRebateTable : TableRow
{
    public uint Id { get; init; }
    public uint GroupId { get; init; }
    public uint CountTrigger { get; init; }
    public List<uint> TriggerRewardItemid { get; init; } = [];
    public List<uint> TriggerRewardItemCount { get; init; } = [];
}
