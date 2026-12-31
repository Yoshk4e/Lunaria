using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class HuntAssets
{
    private readonly Dictionary<uint, PHuntTable> _hunts;
    private readonly Dictionary<uint, PHuntStageTable> _stages;
    private readonly Dictionary<uint, PHuntNodeTable> _nodes;
    private readonly Dictionary<uint, PHuntRefreshBoardTable> _boards;
    private readonly Dictionary<uint, PHuntRefreshCostConfigTable> _speedCosts;
    private readonly Dictionary<uint, uint> _weights;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards;
    private readonly HashSet<(uint Type, uint Task)> _tasks;
    public IReadOnlySet<uint> QuestIds { get; }
    public uint EntryCapacity { get; }
    public uint FirstReplacement { get; }
    public IReadOnlyCollection<PHuntTable> Hunts => _hunts.Values;
    public IReadOnlyCollection<PHuntRefreshBoardTable> Boards => _boards.Values;

    internal HuntAssets(GameData data)
    {
        _hunts = data.PHuntTable.Values.ToDictionary(row => row.Id);
        _stages = data.PHuntStageTable.Values.ToDictionary(row => row.Id);
        _nodes = data.PHuntNodeTable.Values.ToDictionary(row => row.Id);
        _boards = data.PHuntRefreshBoardTable.Values.ToDictionary(row => row.Id);
        _speedCosts = data.PHuntRefreshCostConfigTable.Values.ToDictionary(row => row.Id);
        _weights = data.PHuntRefreshWeightConfigTable.Values.ToDictionary(row => row.Id, row => row.Weight);
        _rewards = _hunts.Values.ToDictionary(row => row.Id, row => data.SystemDrops.RequireFixedRewards(row.DropId));
        QuestIds = _nodes.Values.Where(row => row.TaskType == TaskAssets.Wanted).Select(row => row.TaskId).ToHashSet();

        _tasks = _nodes.Values.Select(row => (row.TaskType, row.TaskId)).ToHashSet();

        var constants = new ConstantTable<HuntConstant, uint>("P_HuntConstConfigTable.json",
            data.PHuntConstConfigTable.Values.ToDictionary(row => row.Key, row => row.Value));
        EntryCapacity = Math.Min((uint)EnmSizeLimit.MaxHuntEntryLen, constants[HuntConstant.MaxHuntEntryCount]);
        FirstReplacement = constants[HuntConstant.NextRefreshHuntId];

        if (_hunts.Values.Any(row => row.StageIdList.Count == 0 || !_weights.ContainsKey(row.Difficulty)
                                                                || row.StageIdList.Any(id =>
                                                                    !_stages.TryGetValue(id, out var stage) || stage.HuntId != row.Id))
            || _stages.Values.Any(row => row.NodeIdList.Count == 0 || row.Percent == 0 ||
                                         row.NodeIdList.Any(id => !_nodes.TryGetValue(id, out var node) || node.HuntId != row.HuntId)
                                         || row.NodeIdList.Sum(id => _nodes[id].Percent) < row.Percent)
            || _nodes.Values.Any(row => !data.Tasks.TaskExists(row.TaskType, row.TaskId))
            || _boards.Values.Any(row => row.Count > (uint)EnmSizeLimit.MaxHuntBoardColumnLen || row.Count != row.FirstRefreshHuntId.Count
                                                                                              || row.Count != row.AcceptRefreshTime.Count ||
                                                                                              row.HuntIds.Concat(row.FirstRefreshHuntId)
                                                                                                  .Any(id => !_hunts.ContainsKey(id)))
            || _speedCosts.Values.Any(row => row.RefreshCostMoney.Count != 2 || row.ReduceTime == 0))
            throw new ResourceException("Hunts", "Invalid native stages, tasks, board columns or refresh costs");
    }

    public PHuntTable? Hunt(uint id) => _hunts.GetValueOrDefault(id);
    public PHuntStageTable? Stage(uint id) => _stages.GetValueOrDefault(id);
    public PHuntNodeTable Node(uint id) => _nodes[id];
    /// <summary>Whether a hunt runs the task. The client shows those on the hunt board instead of the quest panel, main quests included.</summary>
    public bool OwnsTask(uint type, uint task) => _tasks.Contains((type, task));
    public PHuntRefreshBoardTable? Board(uint id) => _boards.GetValueOrDefault(id);
    public PHuntRefreshCostConfigTable? SpeedCost(uint count) => _speedCosts.GetValueOrDefault(count);
    public IReadOnlyList<ItemGrant> Rewards(uint id) => _rewards[id];

    public IReadOnlyList<PHuntNodeTable> Nodes(uint hunt) =>
        _hunts[hunt].StageIdList.SelectMany(id => _stages[id].NodeIdList).Select(id => _nodes[id]).ToArray();

    public uint Select(PHuntRefreshBoardTable board, IReadOnlySet<uint> excluded, Random random)
    {
        var candidates = board.HuntIds.Where(id => !excluded.Contains(id)).ToArray();
        var total = candidates.Sum(id => (long)_weights[_hunts[id].Difficulty]);
        if (total == 0) return 0;

        var value = random.NextInt64(total);

        foreach (var id in candidates)
        {
            value -= _weights[_hunts[id].Difficulty];
            if (value < 0) return id;
        }
        throw new InvalidOperationException("Hunt board weight selection failed");
    }
}
