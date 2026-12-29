using Lunaria.Common.Tracking;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private WantedProgressState __trackedProgress = new();
    [Tracked]
    public partial WantedProgressState Progress { get; private set; }

    public void LoadProgress(WantedProgressState state)
    {
        if (state.ChooseDrops.Count > (int)EnmSizeLimit.MaxWantedChooseDropLen
            || state.ChooseDrops.Select(row => row.Entry).Distinct().Count() != state.ChooseDrops.Count
            || state.ChooseDrops.Any(row => !assets.WantedSelections.Valid(row.Entry, row.Indexes)))
            throw new InvalidDataException("Invalid saved Wanted reward preselection");

        if (state.Memberships.Select(tree => tree.Id).Distinct().Count() != state.Memberships.Count)
            throw new InvalidDataException("Duplicate saved Wanted memberships.");

        foreach (var tree in state.Memberships)
            if (assets.WantedProgress.Tree(tree.Id) is null || tree.Nodes.Distinct().Count() != tree.Nodes.Count
                                                            || tree.Nodes.Any(id => assets.WantedProgress.Node(id)?.TreeId != tree.Id))
                throw new InvalidDataException($"Invalid saved Wanted membership {tree.Id}.");

        if (state.Week != 0 && (assets.WantedProgress.CreditGroupById(state.CreditGroup) is not { } group
                                || state.WeeklyCredit > group.CreditMaxWeek || state.Claimed.Distinct().Count() != state.Claimed.Count
                                || state.Claimed.Any(id => assets.WantedProgress.Award(id) is not { } award
                                                           || award.GroupId != state.CreditGroup || award.Target > state.WeeklyCredit)))
            throw new InvalidDataException("Invalid saved Wanted weekly rewards.");

        Progress = state;
    }

    private WantedMembership Membership(uint id) => Progress.Memberships.FirstOrDefault(tree => tree.Id == id) ?? new(id, 0, []);

    public int ActiveTalentCount(uint treeId) => Membership(treeId).Nodes.Count;

    private void SetMembership(WantedMembership tree) => Progress = Progress with {
        Memberships = Progress.Memberships.Where(previous => previous.Id != tree.Id).Append(tree).OrderBy(row => row.Id).ToArray()
    };

    public OneWantedTalent TalentData(uint id)
    {
        var tree = Membership(id);

        return new OneWantedTalent {
            Id = id, Points = tree.Points,
            PointsUsed = assets.WantedProgress.UsedPoints(tree.Nodes), NodeActived = { tree.Nodes }
        };
    }

    public SCWantedTalentRsp Talents() => new() {
        Result = 0,
        TalentList = { assets.WantedProgress.Trees.Select(tree => TalentData(tree.Id)) }
    };

    public void AddTalentPoints(uint id, uint points)
    {
        if (assets.WantedProgress.Tree(id) is null) throw new InvalidOperationException($"Unknown Wanted tree {id}.");

        var tree = Membership(id);
        SetMembership(tree with { Points = checked(tree.Points + points) });

        if (_run is { } run && assets.Wanted.Poster(assets.Wanted.Entry(run.EntryId)!.WantedPosterId)!.TreeId == id)
            run.Rewards = run.Rewards with { TalentPoints = checked(run.Rewards.TalentPoints + points) };
    }

    public int CheckActivateTalent(uint id)
    {
        if (assets.WantedProgress.Node(id) is not { } node || assets.WantedProgress.Tree(node.TreeId) is not { } definition)
            return (int)EnmTextCode.EnmTextWrongParam;

        var tree = Membership(node.TreeId);

        if (definition.NeedEntryId != 0 && _finishes.GetValueOrDefault(definition.NeedEntryId) == 0)
            return (int)EnmTextCode.EnmTextWantedTalentNotUnlock;
        if (tree.Nodes.Contains(id)) return (int)EnmTextCode.EnmTextWantedTalentExist;

        var prerequisites = node.PreId.Count == 0 || (node.PreType == WantedPrerequisite.All ?
            node.PreId.All(tree.Nodes.Contains) :
            node.PreId.Any(tree.Nodes.Contains));
        if (!prerequisites) return (int)EnmTextCode.EnmTextWantedTalentNodeNotUnlock;
        if (tree.Points < node.NodeConsume) return (int)EnmTextCode.EnmTextWantedTalentPointNotEnough;

        return 0;
    }

    public int ActivateTalent(uint id)
    {
        var code = CheckActivateTalent(id);
        if (code != 0) return code;

        var node = assets.WantedProgress.Node(id)!;
        var tree = Membership(node.TreeId);
        SetMembership(tree with { Points = tree.Points - node.NodeConsume, Nodes = tree.Nodes.Append(id).Order().ToArray() });
        return 0;
    }

    public int ResetTalent(uint id)
    {
        if (assets.WantedProgress.Tree(id) is null) return (int)EnmTextCode.EnmTextWrongParam;

        var tree = Membership(id);
        SetMembership(tree with { Points = checked(tree.Points + assets.WantedProgress.UsedPoints(tree.Nodes)), Nodes = [] });
        return 0;
    }

    private IReadOnlyList<uint> MembershipNodes(uint posterId) => Membership(assets.Wanted.Poster(posterId)!.TreeId).Nodes;
}
