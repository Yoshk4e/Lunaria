using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;

namespace Lunaria.Game.Player.Managers;

public enum WindRoadProgressScope
{
    Instances = 1,
    Subregions = 2
}

public sealed record WindRoadSave
{
    public IReadOnlyList<ulong> Unlocked { get; init; } = [];
}

public sealed partial class WindRoadManager(WindRoadAssets assets) : TrackedObject
{
    private WindRoadSave __tracked_state = new();
    [Tracked] private partial WindRoadSave _state { get; set; }
    public WindRoadSave Save => _state;
    public bool Has(ulong id) => _state.Unlocked.Contains(id);

    public void Unlock(IReadOnlyList<ulong> ids) =>
        _state = _state with { Unlocked = _state.Unlocked.Concat(ids).Distinct().Order().ToArray() };

    public ulong Count(ulong region) => checked((ulong)_state.Unlocked.Count(id => region == 0 || assets.Road(id)!.SubRegionId == region));

    public ulong Progress(IReadOnlyList<string> args)
    {
        if (args.Count == 0) return Count(0);

        if (args.Count != 2 || !Enum.TryParse<WindRoadProgressScope>(args[0], out var scope) || !Enum.IsDefined(scope))
            throw new ResourceException("Wind-road progress", "Invalid native selection scope");

        var targets = UnlockAssets.NumericArgs(args.Skip(1)).ToHashSet();

        return checked((ulong)_state.Unlocked.Count(id =>
            targets.Contains(scope == WindRoadProgressScope.Instances ? id : assets.Road(id)!.SubRegionId)));
    }

    public void Load(WindRoadSave state)
    {
        if (state.Unlocked.Distinct().Count() != state.Unlocked.Count || state.Unlocked.Any(id => assets.Road(id) is null))
            throw new InvalidDataException("Invalid saved wind-road unlocks");

        _state = state;
        AcceptLoadedState();
    }
}
