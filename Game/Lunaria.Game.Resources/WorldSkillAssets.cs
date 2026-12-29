using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class WorldSkillAssets
{
    private readonly Dictionary<uint, PWorldSkillTreeNodeTable> _nodes;
    private readonly Dictionary<(uint Node, uint Level), PWorldSkillTreeNodeLevelTable> _levels;
    private readonly Dictionary<uint, PWorldSkillTreeNodeLevelTable> _levelRows;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _items;
    private readonly Dictionary<uint, IReadOnlyList<(int MoneyType, long Amount)>> _coins;

    internal WorldSkillAssets(GameData data)
    {
        _nodes = data.PWorldSkillTreeNodeTable.Values.ToDictionary(row => row.Id);
        _levels = data.PWorldSkillTreeNodeLevelTable.Values.ToDictionary(row => (row.NodeId, row.Level));
        _levelRows = _levels.Values.ToDictionary(row => row.Id);

        _items = _levels.Values.ToDictionary(row => row.Id, row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(row.Id,
            row.CostItems.SelectMany(value => value.Split('#')).Select(value => value.Replace(':', '='))));

        _coins = _levels.Values.ToDictionary(row => row.Id, row => (IReadOnlyList<(int MoneyType, long Amount)>)RewardStrings.Parse(row.Id,
                row.CostCoin.SelectMany(value => value.Split('#')).Select(value => value.Replace(':', '=')))
            .Select(item => (checked((int)item.ItemId), (long)item.Count)).ToArray());

        if (_nodes.Values.Any(row => !Enum.IsDefined(row.TreeType) || !Enum.IsDefined(row.PrerequisiteRelation)
                                                                   || row.PrerequisiteIds.Count != row.PrerequisiteLevels.Count
                                                                   || row.PrerequisiteIds.Any(id =>
                                                                       !_nodes.TryGetValue(id, out var previous) ||
                                                                       previous.TreeType != row.TreeType))
            || _nodes.Values.GroupBy(row => row.TreeType).Any(group => group.Count() > (int)EnmSizeLimit.MaxWorldSkillTreeNodeNum)
            || _levels.Values.Any(row => !_nodes.ContainsKey(row.NodeId) || row.Level == 0
                                                                         || row.EffectType.Count != row.EffectParams.Count ||
                                                                         row.EffectType.Any(effect => !Enum.IsDefined(effect)))
            || _items.Values.SelectMany(items => items).Any(item => !data.Items.Exists(item.ItemId)))
            throw new ResourceException("World skill trees", "Invalid native nodes, levels, costs or effects");

        foreach (var node in _nodes.Keys)
            if (!_levels.ContainsKey((node, 1)) || _levels.Keys.Where(key => key.Node == node).OrderBy(key => key.Level)
                    .Where((key, index) => key.Level != index + 1).Any())
                throw new ResourceException("World skill trees", $"Non-contiguous levels of node {node}");
    }

    public IReadOnlyCollection<PWorldSkillTreeNodeTable> Nodes => _nodes.Values;
    public PWorldSkillTreeNodeTable? Node(uint id) => _nodes.GetValueOrDefault(id);
    public PWorldSkillTreeNodeLevelTable? Level(uint node, uint level) => _levels.GetValueOrDefault((node, level));
    public PWorldSkillTreeNodeLevelTable? LevelRow(uint id) => _levelRows.GetValueOrDefault(id);
    public long TotalPointCost(WorldSkillTreeKind tree) => _levels.Values
        .Where(row => _nodes[row.NodeId].TreeType == tree).Sum(row => (long)row.CostPoints);
    public IReadOnlyList<ItemGrant> Items(PWorldSkillTreeNodeLevelTable row) => _items[row.Id];
    public IReadOnlyList<(int MoneyType, long Amount)> Coins(PWorldSkillTreeNodeLevelTable row) => _coins[row.Id];

    public uint Scalar(PWorldSkillTreeNodeLevelTable row, WorldSkillEffect effect) => row.EffectType.Select((value, index) => (value, index))
        .Where(pair => pair.value == effect).Aggregate(0u,
            (sum, pair) => checked(sum + uint.Parse(row.EffectParams[pair.index], CultureInfo.InvariantCulture)));
}
