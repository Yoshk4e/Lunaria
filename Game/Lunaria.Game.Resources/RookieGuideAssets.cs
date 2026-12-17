using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class RookieGuideAssets
{
    private readonly Dictionary<uint, PGuidePlatformTable> _guides;
    private readonly Dictionary<uint, CGuideStepTable> _steps;
    private readonly Dictionary<uint, HashSet<uint>> _paths = [];
    private readonly HashSet<uint> _missingSteps = [];
    public IReadOnlyCollection<uint> MissingSteps => _missingSteps;

    public RookieGuideAssets(IEnumerable<PGuidePlatformTable> guides, IEnumerable<CGuideStepTable> steps)
    {
        _guides = guides.ToDictionary(row => row.Id);
        _steps = steps.ToDictionary(row => row.Id);
        foreach (var guide in _guides.Values)
        {
            var path = new HashSet<uint>();
            foreach (var root in new[] { guide.GuideIdPc, guide.GuideIdMobile, guide.GuideIdGamepad }.Where(id => id != 0).Distinct())
            {
                var visited = new HashSet<uint>();
                var next = root;
                while (next != 0 && visited.Add(next) && _steps.TryGetValue(next, out var step))
                {
                    path.Add(next);
                    next = step.GuideInstanceId;
                }
                if (next != 0 && !_steps.ContainsKey(next)) _missingSteps.Add(next);
                else if (next != 0) throw new ResourceException("C_GuideStepTable.json", $"cyclic step path for guide {guide.Id}");
            }
            _paths[guide.Id] = path;
        }
    }

    public bool Exists(uint id) => _guides.ContainsKey(id);
    public bool IsServerSaved(uint id) => _guides.TryGetValue(id, out var row) && row.IsSaveLocal == 0;
    public bool HasStep(uint id, uint step) => _paths.TryGetValue(id, out var path) && path.Contains(step);
    public bool IsFinalStep(uint step) => _steps[step].GuideInstanceId == 0;
    public bool HasEvent(uint id, uint index) => _guides.TryGetValue(id, out var row) && index switch {
        1 => IsPersistent(row.EventType1),
        2 => IsPersistent(row.EventType2),
        3 => IsPersistent(row.EventType3),
        _ => false
    };

    private static bool IsPersistent(GuideLaunchEvent type) => type is GuideLaunchEvent.TaskFinish or GuideLaunchEvent.WorldLevel
        or GuideLaunchEvent.TaskStepFinish or GuideLaunchEvent.TaskStart or GuideLaunchEvent.TaskStepStart
        or GuideLaunchEvent.GuideStepFinish or GuideLaunchEvent.SystemUnlock or GuideLaunchEvent.PlayerLevel or GuideLaunchEvent.UnlockCondition;
}
