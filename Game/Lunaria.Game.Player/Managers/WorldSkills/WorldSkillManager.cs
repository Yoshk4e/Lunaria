using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record WorldSkillNode(uint Id, uint Level);
public sealed record WorldSkillPoints(WorldSkillTreeKind Tree, uint Points);

public sealed record WorldSkillSave
{
    public IReadOnlyList<WorldSkillNode> Nodes { get; init; } = [];
    public IReadOnlyList<WorldSkillPoints> Points { get; init; } = [];
}

public sealed partial class WorldSkillManager(WorldSkillAssets assets) : TrackedObject
{
    private WorldSkillSave __tracked_state = new();
    [Tracked] private partial WorldSkillSave _state { get; set; }
    public WorldSkillSave Save => _state;
    public uint Level(uint id) => _state.Nodes.FirstOrDefault(row => row.Id == id)?.Level ?? 0;
    public uint Points(WorldSkillTreeKind tree) => _state.Points.FirstOrDefault(row => row.Tree == tree)?.Points ?? 0;

    public WorldSkillTreeInfo Tree(WorldSkillTreeKind tree) => new() {
        TreeType = (uint)tree, SkillPoints = Points(tree),
        Nodes = {
            assets.Nodes.Where(row => row.TreeType == tree).OrderBy(row => row.Id)
                .Select(row => new WorldSkillTreeNodeInfo { NodeId = row.Id, Level = Level(row.Id) })
        }
    };

    public SCWorldSkillTreeDataRsp Query() => new() { Trees = { Enum.GetValues<WorldSkillTreeKind>().Select(Tree) } };
    public uint LockPinDurability => _state.Nodes.Where(row => assets.Node(row.Id)!.TreeType == WorldSkillTreeKind.LockPicking)
        .Aggregate(0u, (sum, row) => checked(sum + assets.Scalar(assets.Level(row.Id, row.Level)!, WorldSkillEffect.LockPinDurability)));

    public int CheckUpgrade(uint node, WorldSkillTreeKind tree, Func<uint, bool> condition)
    {
        if (assets.Node(node) is not {} definition || definition.TreeType != tree) return (int)EnmTextCode.EnmTextWorldSkillTreeNodeNotFound;
        if (assets.Level(node, Level(node) + 1) is not {} next) return (int)EnmTextCode.EnmTextWorldSkillTreeAlreadyMaxLevel;

        if (definition.NodeUnlockCondition != 0 && !condition(definition.NodeUnlockCondition))
            return (int)EnmTextCode.EnmTextWorldSkillTreeUnlockConditionNotMet;

        var checks = definition.PrerequisiteIds.Select((id, index) => Level(id) >= definition.PrerequisiteLevels[index]).ToArray();

        if (checks.Length > 0 && !(definition.PrerequisiteRelation == SkillPrerequisiteRelation.And ?
                checks.All(value => value) :
                checks.Any(value => value)))
            return (int)EnmTextCode.EnmTextWorldSkillTreePrerequisiteNotMet;

        return Points(tree) < next.CostPoints ? (int)EnmTextCode.EnmTextWorldSkillTreeNoSkillPoints : 0;
    }

    public void AddPoints(WorldSkillTreeKind tree, uint count) => PutPoints(tree, checked(Points(tree) + count));

    public void Upgrade(uint node)
    {
        var definition = assets.Node(node)!;
        var next = assets.Level(node, Level(node) + 1)!;
        PutPoints(definition.TreeType, Points(definition.TreeType) - next.CostPoints);

        _state = _state with {
            Nodes = _state.Nodes.Where(row => row.Id != node).Append(new(node, next.Level)).OrderBy(row => row.Id).ToArray()
        };
    }

    private void PutPoints(WorldSkillTreeKind tree, uint points) => _state = _state with {
        Points = _state.Points.Where(row => row.Tree != tree).Append(new(tree, points)).OrderBy(row => row.Tree).ToArray()
    };

    public void Load(WorldSkillSave state)
    {
        if (state.Nodes.Select(row => row.Id).Distinct().Count() != state.Nodes.Count
            || state.Nodes.Any(row => row.Level == 0 || assets.Level(row.Id, row.Level) is null)
            || state.Points.Select(row => row.Tree).Distinct().Count() != state.Points.Count ||
            state.Points.Any(row => !Enum.IsDefined(row.Tree)))
            throw new InvalidDataException("Invalid saved world skill tree");

        _state = state;
        AcceptLoadedState();
    }
}
