using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

[GameTable("P_HuntTable.json", Root = "P_HuntTable")]
public sealed record PHuntTable : TableRow
{
    public uint Id { get; init; }
    public List<uint> StageIdList { get; init; } = [];
    public uint Difficulty { get; init; }
    public uint DropId { get; init; }
}

[GameTable("P_HuntStageTable.json", Root = "P_HuntStageTable")]
public sealed record PHuntStageTable : TableRow
{
    public uint Id { get; init; }
    public uint HuntId { get; init; }
    public List<uint> NodeIdList { get; init; } = [];
    public uint Percent { get; init; }
    public uint GiveUpNodeTask { get; init; }
    public uint AutoUnlock { get; init; }
}

[GameTable("P_HuntNodeTable.json", Root = "P_HuntNodeTable")]
public sealed record PHuntNodeTable : TableRow
{
    public uint Id { get; init; }
    public uint HuntId { get; init; }
    public uint Percent { get; init; }
    public uint TaskType { get; init; }
    public uint TaskId { get; init; }
}

[GameTable("P_HuntRefreshBoardTable.json", Root = "P_HuntRefreshBoardTable")]
public sealed record PHuntRefreshBoardTable : TableRow
{
    public uint Id { get; init; }
    public uint Count { get; init; }
    public List<uint> AcceptRefreshTime { get; init; } = [];
    public List<uint> FirstRefreshHuntId { get; init; } = [];
    public List<uint> HuntIds { get; init; } = [];
}

[GameTable("P_HuntRefreshCostConfigTable.json", Root = "P_HuntRefreshCostConfigTable")]
public sealed record PHuntRefreshCostConfigTable : TableRow
{
    public uint Id { get; init; }
    public uint ReduceTime { get; init; }
    public List<uint> RefreshCostMoney { get; init; } = [];
}

[GameTable("P_HuntRefreshWeightConfigTable.json", Root = "P_HuntRefreshWeightConfigTable")]
public sealed record PHuntRefreshWeightConfigTable : TableRow
{
    public uint Id { get; init; }
    public uint Weight { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<HuntConstant>))]
public enum HuntConstant
{
    MaxHuntEntryCount,
    NextRefreshHuntId
}

[GameTable("P_HuntConstConfigTable.json", Root = "P_HuntConstConfigTable")]
public sealed record PHuntConstConfigTable : TableRow
{
    public uint Id { get; init; }
    public HuntConstant Key { get; init; }
    public uint Value { get; init; }
}
