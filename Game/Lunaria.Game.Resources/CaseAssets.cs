using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class CaseAssets
{
    private readonly GameData _assets;
    private readonly Dictionary<uint, PCaseTable> _cases;
    private readonly Dictionary<ulong, PCaseStageTable> _stages;
    private readonly Dictionary<ulong, PCaseClueTable> _clues;
    private readonly Dictionary<ulong, PCaseEvidenceTable> _evidence;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards = [];
    private readonly IReadOnlyDictionary<ulong, uint[]> _endingQuests;

    public CaseAssets(GameData assets)
    {
        _assets = assets;
        _cases = assets.PCaseTable.Values.ToDictionary(row => row.Id);
        _stages = assets.PCaseStageTable.Values.ToDictionary(row => row.Id);
        _clues = assets.PCaseClueTable.Values.ToDictionary(row => row.Id);
        _evidence = assets.PCaseEvidenceTable.Values.ToDictionary(row => row.Id);
        _endingQuests = CaseEndingQuests.Link(assets);
        UnsupportedAdvanceStages = _stages.Values.Where(row => !Enum.IsDefined(row.StageAdvanceType)).Select(row => row.Id).Order().ToArray();
        foreach (var row in _cases.Values)
        {
            if (row.StartStage != 0 && Stage(row.StartStage)?.CaseId != row.Id
                || row.SaveStage.Any(stage => Stage(stage)?.CaseId != row.Id))
                throw new ResourceException("P_CaseTable.json", $"invalid stage reference in case {row.Id}");
            if (row.Reward != 0) _rewards[row.Id] = ReadRewards(row);
            ValidateGraph(row.StartStage, [], []);
        }
        foreach (var stage in _stages.Values)
        {
            if (!_cases.ContainsKey(stage.CaseId) || stage.NextStageList.Any(id => Stage(id)?.CaseId != stage.CaseId)
                || stage.ClueIdList.Concat(stage.GiveClueIdList).Any(id => Clue(id)?.CaseId != stage.CaseId))
                throw new ResourceException("P_CaseStageTable.json", $"invalid stage {stage.Id}");
        }
    }

    private IReadOnlyList<ItemGrant> ReadRewards(PCaseTable row)
    {
        var drop = _assets.PDropTableSystem.Values.FirstOrDefault(drop => drop.Id == row.Reward)
            ?? throw new ResourceException("P_DropTable_System.json", $"case {row.Id} references missing reward {row.Reward}");
        if (drop.SubDrops.Count != 0 || drop.DropGroupId.Count != 0)
            throw new ResourceException("P_DropTable_System.json", $"case reward {row.Reward} needs conditional or random drop resolution");
        var rewards = RewardStrings.Parse(row.Reward, drop.FixedDrop);
        if (rewards.Count == 0 || rewards.Any(reward => !_assets.Items.Exists(reward.ItemId)))
            throw new ResourceException("P_DropTable_System.json", $"case reward {row.Reward} has no valid fixed items");
        return rewards;
    }

    private void ValidateGraph(ulong id, HashSet<ulong> visiting, HashSet<ulong> visited)
    {
        if (id == 0 || visited.Contains(id)) return;
        if (!visiting.Add(id)) throw new ResourceException("P_CaseStageTable.json", $"cyclic stage {id}");
        var stage = Stage(id) ?? throw new ResourceException("P_CaseStageTable.json", $"missing stage {id}");
        foreach (var next in stage.NextStageList) ValidateGraph(next, visiting, visited);
        visiting.Remove(id);
        visited.Add(id);
    }

    public IReadOnlyList<ulong> UnsupportedAdvanceStages { get; }
    public bool CaseExists(uint id) => _cases.ContainsKey(id);
    public PCaseTable? Get(ulong id) => id <= uint.MaxValue ? _cases.GetValueOrDefault((uint)id) : null;
    public IReadOnlyList<ItemGrant> Rewards(uint id) => _rewards.GetValueOrDefault(id) ?? [];
    public PCaseStageTable? Stage(ulong id) => _stages.GetValueOrDefault(id);
    public IEnumerable<PCaseStageTable> Stages => _stages.Values;
    /// <summary>The quests that start when the case reaches the stage.</summary>
    public IReadOnlyList<uint> QuestsAfter(ulong id) => Stage(id) is { AfterTaskId: { Count: > 0 } named } ? named : _endingQuests.GetValueOrDefault(id) ?? [];
    public PCaseClueTable? Clue(ulong id) => _clues.GetValueOrDefault(id);
    public PCaseEvidenceTable? Evidence(ulong id) => _evidence.GetValueOrDefault(id);
    public IReadOnlyList<PCaseEvidenceTable> Evidence(uint id) => _evidence.Values.Where(row => row.CaseId == id).ToArray();
    public IReadOnlyList<uint> Candidates(uint id, uint finished) => finished == 0
        ? Get(id)?.StartStage is > 0 and var start ? [start] : [] : Stage(finished)?.NextStageList ?? [];
    public IReadOnlyList<ulong> StageClues(ulong id) => Stage(id)?.ClueIdList ?? [];
    public IReadOnlyList<ulong> ClueGroup(ulong id) => _assets.CCaseConclusionAddButton.Values
        .Where(row => row.ClueIdList.Contains(id)).SelectMany(row => row.ClueIdList).Distinct().ToArray();
    public bool BoardLocked(uint stage) => _assets.CCaseStageTable.Values.Any(row => row.ServerStageId == stage && row.CaseBoardIsLock);

    public uint NodeFor(ulong clue, uint stage)
    {
        var placements = _assets.CCaseStageCluePlacement.Values.Where(row => row.ClueId == clue
            && _assets.CCaseStageTable.Values.Any(client => client.Id == row.StageId && client.ServerStageId == stage));
        return placements.OrderBy(row => row.Order).FirstOrDefault()?.NodeId
            ?? _assets.CCaseClueUITable.Values.FirstOrDefault(row => row.Id == clue)?.NodeId.FirstOrDefault() ?? 0;
    }

    public bool HasNode(uint caseId, uint node) => node != 0 && _clues.Values.Where(row => row.CaseId == caseId)
        .Any(clue => _assets.CCaseClueUITable.Values.Any(row => row.Id == clue.Id && row.NodeId.Contains(node)))
        || _assets.CCaseStageCluePlacement.Values.Any(row => row.CaseId == caseId && row.NodeId == node);

    public bool HasVideo(uint caseId, uint playId) => playId != 0 && _assets.CCasePerform.Values.Any(row => row.Id == playId)
        && (_assets.CCaseUITable.Values.Any(row => row.Id == caseId && (row.InitialPerformId == playId || row.AcceptPerformId == playId))
            || _assets.CCaseStageTable.Values.Any(row => row.StagePerformId == playId && Stage(row.ServerStageId)?.CaseId == caseId));
}
