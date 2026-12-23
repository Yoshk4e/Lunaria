using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class NewbieAssets
{
    private readonly Dictionary<uint, PNewbieTable> _tasks;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _taskRewards;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _stageRewards;
    public IReadOnlyList<uint> Stages { get; }
    public IEnumerable<PNewbieTable> Tasks => _tasks.Values.OrderBy(row => row.Id);
    public IEnumerable<EventRequirement> Requirements => Tasks.Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args));

    internal NewbieAssets(GameData data)
    {
        _tasks = data.PNewbieTable.Values.ToDictionary(row => row.Id);
        Stages = data.PNewbieStageTable.Values.Select(row => row.Id).Order().ToArray();

        if (Stages.Count == 0 || Stages.Count > (int)EnmSizeLimit.MaxNewbieStagesLen || _tasks.Count > (int)EnmSizeLimit.MaxNewbieLen
            || _tasks.Values.Any(row => row.NeedCount == 0 || !Stages.Contains(row.StageId))
            || Stages.Any(id => !Tasks.Any(row => row.StageId == id)))
            throw new ResourceException("Newbie journeys", "Invalid native stages or objectives");

        _taskRewards = _tasks.Values.ToDictionary(row => row.Id, row => RewardStrings.ParseItems(row.Id, row.Reward, data.Items));

        _stageRewards =
            data.PNewbieStageTable.Values.ToDictionary(row => row.Id, row => RewardStrings.ParseItems(row.Id, row.Reward, data.Items));
    }

    public PNewbieTable? Task(uint id) => _tasks.GetValueOrDefault(id);
    public IReadOnlyList<ItemGrant> TaskRewards(uint id) => _taskRewards[id];
    public IReadOnlyList<ItemGrant> StageRewards(uint id) => _stageRewards[id];
    public uint? PreviousStage(uint id) => Stages.TakeWhile(stage => stage != id).Select(stage => (uint?)stage).LastOrDefault();
}
