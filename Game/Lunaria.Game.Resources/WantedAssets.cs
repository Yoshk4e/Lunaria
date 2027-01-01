using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public enum WantedNpcType
{
    StaminaExchange = 1,
    Shop = 2,
    Adventure = 3,
    RecoverHp = 4,
    Revive = 5,
    Settlement = 6,
    NormalBattle = 7,
    EndlessBattle = 8,
    Transmit = 9,
    ZombieBattle = 10,
    Story = 11,
    TreasureChest = 12,
    UninjuredBattle = 13
}

public enum WantedEventType
{
    Battle = 1,
    Elite = 2,
    Boss = 3,
    Shop = 4,
    Branch = 5,
    Adventure = 6,
    Battle2 = 7,
    EndlessBattle = 8
}

public enum WantedStepType : uint
{
    Common = 1,
    Bonus = 2
}

public sealed class WantedAssets
{
    private readonly Dictionary<uint, SWantedPosterAwardTable> _awards = [];
    private readonly Dictionary<uint, PWPAdvContentTable> _adventureContents = [];
    private readonly Dictionary<uint, PWPAdvDialogTable> _adventureDialogs = [];
    private readonly Dictionary<uint, PWPAdvOptionTable> _adventureOptions = [];
    private readonly Dictionary<uint, PWPAdventureTable> _adventures = [];
    private readonly Dictionary<uint, PWantedPosterBlessTable> _blesses = [];
    private readonly Dictionary<uint, PWantedPosterBlessBondTable> _bonds = [];
    private readonly Dictionary<WantedConstant, uint> _config = [];
    private readonly Dictionary<uint, PWantedPosterCreatureTable> _creatures = [];
    private readonly Dictionary<uint, PWantedPosterEffect> _effects = [];
    private readonly Dictionary<uint, PWantedPosterEntryTable> _entries = [];
    private readonly Dictionary<uint, IReadOnlyList<PWantedPosterEntryTable>> _entriesByPoster;
    private readonly Dictionary<uint, PWantedPosterEventTable> _events = [];
    private readonly Dictionary<uint, PWPRoomTable> _roomEntrances = [];
    private readonly Dictionary<uint, PWantedPosterNPC> _npcs = [];
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _firstClearRewards = [];

    private readonly Dictionary<uint, PWantedPosterTable> _posters = [];
    private readonly HashSet<uint> _runCurrencies = [];
    private readonly Dictionary<uint, PWantedPosterRelicTable> _relics = [];
    private readonly List<PWantedPosterRevive> _reviveCosts = [];
    private readonly Dictionary<uint, uint> _routeSteps = [];
    private readonly Dictionary<uint, PWantedPosterShop> _shops = [];
    private readonly Dictionary<(uint EntryId, uint StepCount), PWantedPosterStepCountTable> _stepCounts = [];
    private readonly Dictionary<(uint Route, uint Step), List<PWantedPosterProcessTable>> _steps = [];

    private const uint RoomEntranceIndex = 1;

    public WantedAssets(
        IReadOnlyDictionary<string, PWantedPosterTable> posters,
        IReadOnlyDictionary<string, PWantedPosterEntryTable> entries,
        IReadOnlyDictionary<string, PWantedPosterProcessTable> processes,
        IReadOnlyDictionary<string, PWantedPosterEventTable> events,
        IReadOnlyDictionary<string, PWPRoomTable> roomPoints,
        IReadOnlyDictionary<string, PWantedPosterStepCountTable> stepCounts,
        IReadOnlyDictionary<string, PWantedPosterNPC> npcs,
        IReadOnlyDictionary<string, PWantedPosterBlessTable> blesses,
        IReadOnlyDictionary<string, PWantedPosterBlessBondTable> bonds,
        IReadOnlyDictionary<string, PWantedPosterRelicTable> relics,
        IReadOnlyDictionary<string, PWantedPosterCreatureTable> creatures,
        IReadOnlyDictionary<string, PWantedPosterShop> shops,
        IReadOnlyDictionary<string, PWantedPosterRevive> revives,
        IReadOnlyDictionary<string, PWPAdventureTable> adventures,
        IReadOnlyDictionary<string, PWPAdvContentTable> adventureContents,
        IReadOnlyDictionary<string, PWPAdvDialogTable> adventureDialogs,
        IReadOnlyDictionary<string, PWPAdvOptionTable> adventureOptions,
        IReadOnlyDictionary<string, PWantedPosterConfig> config,
        IReadOnlyDictionary<string, PWantedPosterEffect> effects,
        IReadOnlyDictionary<string, SWantedPosterAwardTable> awards,
        IReadOnlyDictionary<string, PDropTableSystem> systemDrops,
        ItemAssets items
    )
    {
        foreach (var row in awards.Values)
        {
            if (row.Probability > 100 || !Enum.IsDefined(row.Behavior) || !Enum.IsDefined(row.Evidence)
                || row.Rule.MinCount < 1 || row.Rule.MaxCount < row.Rule.MinCount || row.Rule.MaxCount > 16
                || row.Rule.Weights.Values.Any(weight => weight == 0)
                || !Enum.IsDefined(row.Rule.Currency))
                throw new ResourceException("S_WantedPosterAwardTable.json", $"invalid award {row.Id}");

            _awards.Add(row.Id, row);
        }

        foreach (var row in posters.Values)
        {
            _posters[row.Id] = row;

            if (row.CurrencyId == 0 || !items.Exists(row.CurrencyId))
                throw new ResourceException("P_WantedPosterTable.json", $"Unknown currency for Wanted poster {row.Id}.");

            _runCurrencies.Add(row.CurrencyId);
        }

        foreach (var row in entries.Values)
        {
            _entries[row.Id] = row;

            if (row.FirstAward == 0)
            {
                _firstClearRewards[row.Id] = [];
                continue;
            }

            if (!systemDrops.TryGetValue(row.FirstAward.ToString(), out var drop)
                || drop.SubDrops.Count != 0 || drop.DropGroupId.Count != 0 || drop.ShowType != 1)
                throw new ResourceException("P_DropTable_System.json",
                    $"Wanted entry {row.Id} needs a supported fixed first-clear drop {row.FirstAward}.");

            var grants = RewardStrings.Parse(drop.Id, drop.FixedDrop);

            if (grants.Any(grant => !items.Exists(grant.ItemId)))
                throw new ResourceException("P_DropTable_System.json", $"Wanted first-clear drop {drop.Id} references an unknown item.");

            _firstClearRewards[row.Id] = grants;
        }

        foreach (var row in processes.Values)
        {
            (_steps.TryGetValue((row.RouteId, row.StepCount), out var list) ? list : _steps[(row.RouteId, row.StepCount)] = []).Add(row);
            _routeSteps[row.RouteId] = Math.Max(_routeSteps.GetValueOrDefault(row.RouteId), row.StepCount);
        }

        foreach (var row in events.Values)
        {
            _events[row.Id] = row;
        }

        foreach (var row in roomPoints.Values.Where(row => row.Index == RoomEntranceIndex))
        {
            _roomEntrances[row.RoomId] = row;
        }

        foreach (var row in stepCounts.Values)
        {
            _stepCounts[(row.EntryId, row.StepCount)] = row;
        }

        foreach (var row in npcs.Values)
        {
            _npcs[row.Id] = row;
        }

        foreach (var row in blesses.Values)
        {
            _blesses[row.Id] = row;
        }

        foreach (var row in bonds.Values)
        {
            _bonds[row.Id] = row;
        }

        foreach (var row in relics.Values)
        {
            _relics[row.Id] = row;
        }

        foreach (var row in creatures.Values)
        {
            _creatures[row.Id] = row;
        }

        foreach (var row in shops.Values)
        {
            _shops[row.Id] = row;
        }

        _reviveCosts.AddRange(revives.Values.OrderBy(row => row.Id));

        foreach (var row in adventures.Values)
        {
            _adventures[row.Id] = row;
        }

        foreach (var row in adventureContents.Values)
        {
            _adventureContents[row.Id] = row;
        }

        foreach (var row in adventureDialogs.Values)
        {
            _adventureDialogs[row.Id] = row;
        }

        foreach (var row in adventureOptions.Values)
        {
            if (row.BattleNpcId != 0 && Npc(row.BattleNpcId) is not { NpcType: (uint)WantedNpcType.NormalBattle, Params: > 0 })
                throw new ResourceException("P_WPAdvOptionTable.json", $"Adventure option {row.Id} references invalid battle NPC {row.BattleNpcId}.");

            _adventureOptions[row.Id] = row;
        }

        foreach (var row in config.Values)
        {
            if (decimal.TryParse(row.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && value >= 0 && value <= uint.MaxValue && decimal.Truncate(value) == value)
                _config[row.Key] = (uint)value;
        }

        foreach (var row in effects.Values)
        {
            _effects[row.Id] = row;
        }

        if (_posters.Count == 0)
            throw new ResourceException("P_WantedPosterTable.json", "p_wantedpostertable has no rows");

        if (_entries.Count == 0)
            throw new ResourceException("P_WantedPosterEntryTable.json", "p_wantedposterentrytable has no rows");

        if (_steps.Count == 0)
            throw new ResourceException("P_WantedPosterProcessTable.json", "p_wantedposterprocesstable has no rows");

        if (_events.Count == 0)
            throw new ResourceException("P_WantedPosterEventTable.json", "p_wantedpostereventtable has no rows");

        // Pool IDs are not NPC IDs. The recovered tables omit pool membership.
        foreach (var entry in _entries.Values)
        {
            if (!_posters.ContainsKey(entry.WantedPosterId))
                throw new ResourceException(
                    "P_WantedPosterTable.json", $"entry {entry.Id} references missing poster {entry.WantedPosterId}");

            foreach (var route in new[] { entry.FristRouteId, entry.NormalRouteId })
            {
                if (route != 0 && !_routeSteps.ContainsKey(route))
                    throw new ResourceException(
                        "P_WantedPosterProcessTable.json", $"entry {entry.Id} references empty route {route}");
            }
        }

        _entriesByPoster = _entries.Values.GroupBy(row => row.WantedPosterId)
            .ToDictionary(group => group.Key,
                group => (IReadOnlyList<PWantedPosterEntryTable>)Array.AsReadOnly(group.OrderBy(row => row.Difficulty).ToArray()));
        AllPosters = Array.AsReadOnly(_entriesByPoster.Keys.Order().ToArray());
        AllRelics = Array.AsReadOnly(_relics.Values.OrderBy(row => row.Id).ToArray());
        AllCreatures = Array.AsReadOnly(_creatures.Values.OrderBy(row => row.Id).ToArray());
        AllBlesses = Array.AsReadOnly(_blesses.Values.OrderBy(row => row.Id).ToArray());
    }

    public IReadOnlyList<uint> AllPosters { get; }

    public IReadOnlyList<PWantedPosterRelicTable> AllRelics { get; }

    public IReadOnlyList<PWantedPosterCreatureTable> AllCreatures { get; }

    public uint CreatureMaxCount => _config[WantedConstant.CreatureMaxCount];
    public uint GemEvolutionListLength => _config[WantedConstant.GemEvolutionListLength];
    public uint GemMergeListLength => _config[WantedConstant.GemMergeListLength];

    public uint ReviveMaxHp => _config[WantedConstant.ReviveMaxHp];
    public uint StaminaWeekFreeCount => _config[WantedConstant.WantedStaminaWeekFreeCnt];

    public string? MissingRunData(uint entryId, WantedEventPoolAssets eventPools)
    {
        var entry = Entry(entryId) ?? throw new ArgumentOutOfRangeException(nameof(entryId));

        foreach (var route in new[] { entry.FristRouteId, entry.NormalRouteId }.Distinct())
        foreach (var process in _steps.Where(pair => pair.Key.Route == route).SelectMany(pair => pair.Value))
        {
            if (process.StepType == (uint)WantedStepType.Bonus && entry.EndlessMax != 1)
                return $"route {route} requires unsupported repeat-wave progression (cap {entry.EndlessMax})";

            foreach (var poolId in process.Pool)
            {
                var pool = eventPools.Entries(poolId);

                if (pool.Count == 0)
                    return $"missing event pool {poolId} for route {route}";

                foreach (var candidate in pool)
                {
                    var eventId = candidate.EventId;
                    if (Event(eventId) is not {} row) return $"event pool {poolId} references missing event {eventId}";

                    foreach (var awardId in row.EventFinishAward)
                        if (MissingAward(awardId) is {} error)
                            return error;
                }
            }
        }

        foreach (var awardId in entry.InitialAward)
            if (MissingAward(awardId) is {} error)
                return error;

        return null;
    }

    private string? MissingAward(uint id)
    {
        if (!_awards.TryGetValue(id, out var award))
            return $"missing server award definition {id}";

        if (award.Behavior is EWantedAwardType.ChangeHP)
            return $"award {id} requires an unmigrated reward behavior {award.Behavior}";

        return null;
    }

    public PWantedPosterTable? Poster(uint id) => _posters.GetValueOrDefault(id);
    public PWantedPosterTable? PosterForEntry(uint entryId) => Entry(entryId) is {} entry ? Poster(entry.WantedPosterId) : null;
    public SWantedPosterAwardTable? Award(uint id) => _awards.GetValueOrDefault(id);
    public IReadOnlyCollection<SWantedPosterAwardTable> Awards => _awards.Values;
    public IReadOnlyList<PWantedPosterBlessTable> AllBlesses { get; }
    public PWantedPosterEntryTable? Entry(uint id) => _entries.GetValueOrDefault(id);
    public IReadOnlyList<ItemGrant> FirstClearRewards(uint entryId) => _firstClearRewards[entryId];
    public PWantedPosterEventTable? Event(uint id) => _events.GetValueOrDefault(id);

    /// <summary>The client puts the role back at the same point of the room when it retries a battle.</summary>
    public TaskSpawnPoint? RoomEntrance(ulong mapId, uint eventId)
    {
        if (Event(eventId) is not {} row || !_roomEntrances.TryGetValue(row.RoomId, out var point)) return null;

        var position = FVectorText.Parse(point.BirthPos, "P_WPRoomTable.birthPos");
        var rotation = FVectorText.Parse(point.BirthRotation, "P_WPRoomTable.birthRotation");
        return new(mapId, position.X, position.Y, position.Z, rotation.X, rotation.Y, rotation.Z);
    }
    public PWantedPosterNPC? Npc(uint id) => _npcs.GetValueOrDefault(id);

    /// <summary>Whether a NormalBattle or EndlessBattle wanted NPC starts this battlefield (P_WantedPosterNPC.Params).</summary>
    public bool IsNpcBattlefield(uint battlefieldId) => _npcs.Values.Any(npc =>
        npc.NpcType is (uint)WantedNpcType.NormalBattle or (uint)WantedNpcType.EndlessBattle && npc.Params == battlefieldId);

    public PWantedPosterBlessTable? Bless(uint id) => _blesses.GetValueOrDefault(id);
    public PWantedPosterRelicTable? Relic(uint id) => _relics.GetValueOrDefault(id);
    public PWantedPosterCreatureTable? Creature(uint id) => _creatures.GetValueOrDefault(id);
    public PWantedPosterShop? Shop(uint id) => _shops.GetValueOrDefault(id);

    public PWantedPosterEffect Effect(uint id) => _effects.TryGetValue(id, out var effect) ?
        effect :
        throw new ResourceException("P_WantedPosterEffect.json", $"Missing Wanted effect {id}.");

    public IReadOnlyCollection<PWantedPosterShop> AllShops => _shops.Values;
    public IReadOnlySet<uint> RunCurrencies => _runCurrencies;
    public PWPAdventureTable? Adventure(uint id) => _adventures.GetValueOrDefault(id);
    public PWPAdvContentTable? AdventureContent(uint id) => _adventureContents.GetValueOrDefault(id);
    public PWPAdvDialogTable? AdventureDialog(uint id) => _adventureDialogs.GetValueOrDefault(id);

    public bool TryAdvanceAdventure(uint adventureId, uint contentId, uint dialogId, out uint next, int optionResult = 0)
    {
        next = 0;
        if (AdventureContent(contentId) is not {} content || content.AdventureId != adventureId) return false;

        if (content.Type == WantedAdventureContentType.Choice)
        {
            if (!content.DialogId.Contains(dialogId) || AdventureOption(dialogId) is not {} option) return false;

            next = optionResult == (int)WantedAdventureOptionResult.Success ? option.SuccessNextContentId : option.FailNextContentId;
            return true;
        }
        if (content.Type != WantedAdventureContentType.Dialog) return false;

        var current = content.DialogId.FirstOrDefault();
        var visited = new HashSet<uint>();

        while (current != 0 && visited.Add(current) && AdventureDialog(current) is {} dialog)
        {
            if (current == dialogId && dialog.NextId == 0)
            {
                next = content.NextDialogId.FirstOrDefault();
                return true;
            }
            current = dialog.NextId;
        }
        return false;
    }

    public PWPAdvOptionTable? AdventureOption(uint id) => _adventureOptions.GetValueOrDefault(id);
    public uint AdventureBattlefield(uint optionId) => Npc(AdventureOption(optionId)?.BattleNpcId ?? 0)?.Params ?? 0;
    public PWantedPosterStepCountTable? StepCount(uint entryId, uint step) => _stepCounts.GetValueOrDefault((entryId, step));

    public IReadOnlyList<PWantedPosterEntryTable> EntriesOf(uint posterId) =>
        _entriesByPoster.GetValueOrDefault(posterId) ?? [];

    public IReadOnlyList<PWantedPosterProcessTable> StepsOf(uint routeId, uint step) =>
        _steps.GetValueOrDefault((routeId, step)) ?? [];

    public uint MaxStep(uint routeId) => _routeSteps.GetValueOrDefault(routeId);

    public IReadOnlyList<PWantedPosterEventTable> EventsOfType(uint wantedEventType) =>
        _events.Values.Where(row => row.WantedEventType == wantedEventType).OrderBy(row => row.Id).ToList();

    public IReadOnlyList<PWantedPosterBlessTable> BlessesOfType(uint blessType) =>
        _blesses.Values.Where(row => row.BlessType == blessType).OrderBy(row => row.Id).ToList();

    /// <summary>Each revived character consumes the next price tier within the run.</summary>
    public uint? ReviveCost(uint alreadyRevived, uint characterCount)
    {
        if (characterCount == 0 || (ulong)alreadyRevived + characterCount > (ulong)_reviveCosts.Count) return null;

        ulong cost = 0;

        for (uint index = 1; index <= characterCount; index++)
        {
            if (_reviveCosts.FirstOrDefault(row => row.Id == alreadyRevived + index) is not {} price) return null;

            cost += price.Type;
        }
        return cost <= uint.MaxValue ? (uint)cost : null;
    }
}
