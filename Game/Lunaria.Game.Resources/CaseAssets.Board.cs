namespace Lunaria.Game.Resources;

public sealed partial class CaseAssets
{
    private readonly HashSet<uint> _lockedBoards = [];
    private readonly Dictionary<(ulong Clue, uint Stage), uint> _stageNodes = [];
    private readonly Dictionary<ulong, uint> _fallbackNodes = [];
    private readonly HashSet<(uint Case, uint Node)> _boardNodes = [];
    private readonly HashSet<(uint Case, uint Video)> _caseVideos = [];

    private void IndexBoard(GameData assets)
    {
        var clientStages = assets.CCaseStageTable.Values.ToLookup(row => row.Id);
        foreach (var stage in assets.CCaseStageTable.Values.Where(row => row.CaseBoardIsLock))
            _lockedBoards.Add(stage.ServerStageId);

        foreach (var placement in assets.CCaseStageCluePlacement.Values.OrderBy(row => row.Order))
            foreach (var stage in clientStages[placement.StageId])
                _stageNodes.TryAdd((placement.ClueId, stage.ServerStageId), placement.NodeId);

        foreach (var clue in assets.CCaseClueUITable.Values)
            _fallbackNodes.TryAdd(clue.Id, clue.NodeId.FirstOrDefault());

        IndexBoardNodes(assets);
        IndexCaseVideos(assets);
    }

    private void IndexBoardNodes(GameData assets)
    {
        var clientClues = assets.CCaseClueUITable.Values.ToLookup(row => (ulong)row.Id);
        foreach (var clue in _clues.Values)
            foreach (var node in clientClues[clue.Id].SelectMany(row => row.NodeId).Where(node => node != 0))
                _boardNodes.Add((clue.CaseId, node));

        // Explicit placements are also accepted when no server clue exists.
        foreach (var placement in assets.CCaseStageCluePlacement.Values)
            _boardNodes.Add((placement.CaseId, placement.NodeId));
    }

    private void IndexCaseVideos(GameData assets)
    {
        var performances = assets.CCasePerform.Values.Select(row => row.Id).ToHashSet();
        void Add(uint caseId, uint video)
        {
            if (video != 0 && performances.Contains(video)) _caseVideos.Add((caseId, video));
        }

        foreach (var row in assets.CCaseUITable.Values)
        {
            Add(row.Id, row.InitialPerformId);
            Add(row.Id, row.AcceptPerformId);
        }
        foreach (var row in assets.CCaseStageTable.Values)
            if (Stage(row.ServerStageId) is {} stage) Add(stage.CaseId, row.StagePerformId);
    }

    public bool BoardLocked(uint stage) => _lockedBoards.Contains(stage);

    public uint NodeFor(ulong clue, uint stage) => _stageNodes.TryGetValue((clue, stage), out var node) ? node
        : _fallbackNodes.GetValueOrDefault(clue);

    public bool HasNode(uint caseId, uint node) => _boardNodes.Contains((caseId, node));

    public bool HasVideo(uint caseId, uint playId) => _caseVideos.Contains((caseId, playId));
}
