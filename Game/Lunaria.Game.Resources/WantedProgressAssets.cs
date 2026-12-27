using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class WantedProgressAssets
{
    private readonly Dictionary<uint, PWPTalentTable> _trees;
    private readonly Dictionary<uint, PWPTalentNodeTable> _nodes;
    private readonly PWPCreditTable[] _credits;
    private readonly Dictionary<uint, PWPCreditAwardTable> _awards;

    public WantedProgressAssets(
        IEnumerable<PWPTalentTable> trees,
        IEnumerable<PWPTalentNodeTable> nodes,
        IEnumerable<PWPCreditTable> credits,
        IEnumerable<PWPCreditAwardTable> awards,
        ItemAssets items
    )
    {
        _trees = trees.ToDictionary(row => row.Id);
        _nodes = nodes.ToDictionary(row => row.Id);
        _credits = credits.OrderBy(row => row.WorldLevel).ToArray();
        _awards = awards.ToDictionary(row => row.Id);

        foreach (var tree in _trees.Values)
            if (!items.Exists(tree.ItemId))
                throw new ResourceException("P_WPTalentTable.json", $"Unknown currency for tree {tree.Id}.");

        foreach (var node in _nodes.Values)
            if (!_trees.ContainsKey(node.TreeId) || !Enum.IsDefined(node.PreType)
                                                 || node.PreId.Any(id =>
                                                     !_nodes.TryGetValue(id, out var parent) || parent.TreeId != node.TreeId))
                throw new ResourceException("P_WPTalentNodeTable.json", $"Invalid prerequisites for node {node.Id}.");

        if (_credits.Length == 0 || _credits.Any(row => row.CreditMaxWeek == 0))
            throw new ResourceException("P_WPCreditTable.json", "Missing weekly credit groups.");

        foreach (var award in _awards.Values)
            if (!_credits.Any(group => group.Id == award.GroupId && award.Target <= group.CreditMaxWeek)
                || RewardStrings.Parse(award.Id, award.Award).Any(grant => !items.Exists(grant.ItemId)))
                throw new ResourceException("P_WPCreditAwardTable.json", $"Invalid reward {award.Id}.");
    }

    public IEnumerable<PWPTalentTable> Trees => _trees.Values;
    public IEnumerable<PWPTalentNodeTable> Nodes => _nodes.Values;
    public PWPTalentTable? Tree(uint id) => _trees.GetValueOrDefault(id);
    public PWPTalentNodeTable? Node(uint id) => _nodes.GetValueOrDefault(id);
    public PWPCreditTable CreditGroup(uint worldLevel) => _credits.LastOrDefault(row => row.WorldLevel <= worldLevel) ?? _credits[0];
    public PWPCreditTable? CreditGroupById(uint id) => _credits.FirstOrDefault(row => row.Id == id);
    public IEnumerable<PWPCreditAwardTable> Awards(uint group) => _awards.Values.Where(row => row.GroupId == group).OrderBy(row => row.Target);
    public PWPCreditAwardTable? Award(uint id) => _awards.GetValueOrDefault(id);

    public IReadOnlyList<ItemGrant> CreditReward(uint id)
    {
        var row = _awards[id];
        return RewardStrings.Parse(row.Id, row.Award);
    }

    public uint UsedPoints(IEnumerable<uint> nodes) => checked((uint)nodes.Sum(id => (long)_nodes[id].NodeConsume));
}
