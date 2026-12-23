using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class MemoryManager(MemoryAssets assets) : TrackedObject
{
    private MemorySave __tracked_state = new();
    [Tracked] private partial MemorySave _state { get; set; }
    public MemorySave Save => _state;
    public DistrictMemory District(uint id) => _state.Districts.FirstOrDefault(row => row.Id == id) ?? new(id);

    public EnmObserveCollectibleState Observed(uint id) => _state.Observations.FirstOrDefault(row => row.Id == id)?.State
                                                           ?? EnmObserveCollectibleState.EnmOcsNotObserved;

    public void SetTrack(ulong id) => _state = _state with { TrackedCore = id };

    public EnmNpcInteractRecordState InteractionState(ulong id) => _state.Interactions.FirstOrDefault(row => row.Id == id)?.State
                                                                   ?? EnmNpcInteractRecordState.Invalid;

    public IReadOnlyList<uint> RecordInteraction(ulong id, EnmNpcInteractRecordState state)
    {
        var unlocked = state == EnmNpcInteractRecordState.Finished ?
            assets.Interaction(id)!.CompendiumList.Except(_state.UnlockedEntries).ToArray() :
            [];

        _state = _state with {
            Interactions = _state.Interactions.Where(row => row.Id != id).Append(new(id, state)).OrderBy(row => row.Id).ToArray(),
            UnlockedEntries = _state.UnlockedEntries.Concat(unlocked).Order().ToArray()
        };
        return unlocked;
    }

    public IReadOnlyList<uint> RecordAcquired(IEnumerable<uint> ids)
    {
        var acquired = _state.AcquiredContent.Concat(ids.Where(id => assets.Entries.Any(row =>
                row.ContentType is CompendiumKind.Book or CompendiumKind.Equipment && row.ContentParam.Contains(id)))).Distinct().Order()
            .ToArray();

        var unlocked = assets.Entries.Where(row => row.ContentType is CompendiumKind.Book or CompendiumKind.Equipment
                                                   && row.ContentParam.Any(acquired.Contains)).Select(row => row.Id)
            .Except(_state.UnlockedEntries).Order().ToArray();
        if (acquired.Length == _state.AcquiredContent.Count && unlocked.Length == 0) return [];

        _state = _state with { AcquiredContent = acquired, UnlockedEntries = _state.UnlockedEntries.Concat(unlocked).Order().ToArray() };
        return unlocked;
    }

    public EnmCompendiumUnlockState EntryState(uint id) => _state.UnlockedEntries.Contains(id) ?
        EnmCompendiumUnlockState.EnmCusUnlocked :
        EnmCompendiumUnlockState.EnmCusLocked;

    public uint Collected(CompendiumKind type) =>
        checked((uint)assets.Entries.Count(row => assets.Kind(row) == type && _state.UnlockedEntries.Contains(row.Id)));

    public void ClaimAwards(IReadOnlyList<uint> ids) =>
        _state = _state with { ClaimedAwards = _state.ClaimedAwards.Concat(ids).Distinct().Order().ToArray() };

    public void ReadBook(uint id) => _state = _state with { ReadBooks = _state.ReadBooks.Append(id).Distinct().Order().ToArray() };

    public void Observe(uint id, EnmObserveCollectibleState state) => _state = _state with {
        Observations = _state.Observations.Where(row => row.Id != id).Append(new(id, state)).OrderBy(row => row.Id).ToArray()
    };

    public DistrictMemory Gain(uint id, ulong amount)
    {
        var current = District(id);
        var exp = checked(current.Experience + amount);
        var level = current.Level;

        while (assets.Level(id, level + 1) is {} next && exp >= next.LevelExp)
        {
            exp -= next.LevelExp;
            level++;
        }
        var state = current with { Level = level, Experience = assets.Level(id, level + 1) is null ? 0 : checked((uint)exp) };
        PutDistrict(state);
        return state;
    }

    public ulong RemainingExperience(uint id)
    {
        var current = District(id);

        return Enumerable.Range(checked((int)current.Level + 1), checked((int)(assets.MaxLevel(id) - current.Level)))
            .Aggregate(0UL, (sum, level) => sum + assets.Level(id, checked((uint)level))!.LevelExp) - current.Experience;
    }

    public IReadOnlyList<uint> ClaimLevels(uint id)
    {
        var current = District(id);
        var levels = Enumerable.Range(1, checked((int)current.Level)).Select(level => (uint)level).Except(current.ClaimedLevels).ToArray();
        PutDistrict(current with { ClaimedLevels = current.ClaimedLevels.Concat(levels).Order().ToArray() });
        return levels;
    }

    private void PutDistrict(DistrictMemory value) => _state = _state with {
        Districts = _state.Districts.Where(row => row.Id != value.Id).Append(value).OrderBy(row => row.Id).ToArray()
    };

    public void Load(MemorySave state)
    {
        if (state.Districts.Select(row => row.Id).Distinct().Count() != state.Districts.Count
            || state.Districts.Any(row => assets.District(row.Id) is null || row.Level > assets.MaxLevel(row.Id)
                                                                          || (assets.Level(row.Id, row.Level + 1) is {} next ?
                                                                              row.Experience >= next.LevelExp :
                                                                              row.Experience != 0)
                                                                          || row.ClaimedLevels.Distinct().Count() != row.ClaimedLevels.Count ||
                                                                          row.ClaimedLevels.Any(level => level == 0 || level > row.Level))
            || state.Observations.Select(row => row.Id).Distinct().Count() != state.Observations.Count
            || state.Observations.Any(row => assets.Observation(row.Id) is null
                                             || row.State is not (EnmObserveCollectibleState.EnmOcsMarked
                                                 or EnmObserveCollectibleState.EnmOcsFullyObserved))
            || state.Interactions.Count > (int)EnmSizeLimit.MaxNpcInteractRecordLen
            || state.Interactions.Select(row => row.Id).Distinct().Count() != state.Interactions.Count
            || state.Interactions.Any(row => assets.Interaction(row.Id) is null
                                             || row.State is not (EnmNpcInteractRecordState.Started or EnmNpcInteractRecordState.Finished)
                                             || row.State == EnmNpcInteractRecordState.Finished && assets.Interaction(row.Id)!.CompendiumList
                                                 .Except(state.UnlockedEntries).Any())
            || !UniqueKnown(state.ReadBooks, assets.IsBook)
            || state.ReadBooks.Except(state.AcquiredContent).Any()
            || !UniqueKnown(state.AcquiredContent,
                id => assets.Entries.Any(row =>
                    row.ContentType is CompendiumKind.Book or CompendiumKind.Equipment && row.ContentParam.Contains(id)))
            || !UniqueKnown(state.UnlockedEntries, id => assets.Entry(id) is not null)
            || !UniqueKnown(state.ClaimedAwards, id => assets.Award(id) is not null)
            || state.ClaimedAwards.Count > (int)EnmSizeLimit.MaxCompendiumAwardClaimedLen
            || state.TrackedCore != 0 && !assets.IsCoreInstance(state.TrackedCore))
            throw new InvalidDataException("Invalid saved Compendium or Urban Memories state");

        _state = state;
        AcceptLoadedState();
    }

    private static bool UniqueKnown(IReadOnlyList<uint> ids, Func<uint, bool> known) => ids.Distinct().Count() == ids.Count && ids.All(known);
}
