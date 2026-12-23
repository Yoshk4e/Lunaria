using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record DistrictMemory(uint Id, uint Level = 0, uint Experience = 0)
{
    public IReadOnlyList<uint> ClaimedLevels { get; init; } = [];
}

public sealed record ObservationMemory(uint Id, EnmObserveCollectibleState State);
public sealed record NpcInteractionMemory(ulong Id, EnmNpcInteractRecordState State);

public sealed record MemorySave
{
    public IReadOnlyList<DistrictMemory> Districts { get; init; } = [];
    public IReadOnlyList<ObservationMemory> Observations { get; init; } = [];
    public IReadOnlyList<NpcInteractionMemory> Interactions { get; init; } = [];
    public IReadOnlyList<uint> ReadBooks { get; init; } = [];
    public IReadOnlyList<uint> AcquiredContent { get; init; } = [];
    public IReadOnlyList<uint> UnlockedEntries { get; init; } = [];
    public IReadOnlyList<uint> ClaimedAwards { get; init; } = [];
    public ulong TrackedCore { get; init; }
}
