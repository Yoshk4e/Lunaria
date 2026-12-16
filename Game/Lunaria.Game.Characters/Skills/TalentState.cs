using System.Collections.Immutable;
using Msg;

namespace Lunaria.Game.Characters;

public sealed record TalentNodeState(uint NodeId, uint Level, uint ExtraLevel)
{
    public TalentNodeInfo ToProto() => new() {
        NodeId = NodeId,
        Level = Level,
        ExtraLevel = ExtraLevel
    };
}

public sealed record TalentState
{
    public ImmutableSortedDictionary<uint, TalentNodeState> Nodes { get; private init; } =
        ImmutableSortedDictionary<uint, TalentNodeState>.Empty;

    public TalentState() { }

    public TalentState(IEnumerable<TalentNodeState> nodes)
    {
        Nodes = nodes.ToImmutableSortedDictionary(node => node.NodeId, node => node);
    }

    public TalentNodeState Node(uint nodeId) => Nodes.GetValueOrDefault(nodeId) ?? new TalentNodeState(nodeId, 0, 0);

    public TalentState WithNode(TalentNodeState node) => this with { Nodes = Nodes.SetItem(node.NodeId, node) };
}
