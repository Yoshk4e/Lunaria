using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class MemoryAssets
{
    private readonly Dictionary<uint, PCompendiumTypeTable> _types;
    private readonly Dictionary<uint, PCompendiumContentTable> _entries;
    private readonly Dictionary<uint, PCompendiumAwardTable> _awards;
    private readonly Dictionary<uint, PUrbanMemoryTable> _districts;
    private readonly Dictionary<(uint District, uint Level), PUrbanMemoryLevelGroupTable> _levels;
    private readonly Dictionary<ulong, PUrbanMemoryLevelGroupTable> _gates;
    private readonly Dictionary<uint, PObserveCollectionTable> _observations;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _observationRewards;
    private readonly Dictionary<(uint District, uint Level), IReadOnlyList<ItemGrant>> _levelRewards;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _compendiumRewards;
    private readonly HashSet<ulong> _coreInstances;
    private readonly Dictionary<ulong, PNpcInteractDispatchTable> _interactions;
    private readonly Dictionary<ulong, IReadOnlyList<ItemGrant>> _interactionRewards = [];

    internal MemoryAssets(GameData data)
    {
        _types = data.PCompendiumTypeTable.Values.ToDictionary(row => row.Id);
        _entries = data.PCompendiumContentTable.Values.ToDictionary(row => row.Id);
        _interactions = data.PNpcInteractDispatchTable.Values.ToDictionary(row => row.Id);

        if (_interactions.Count > (int)Msg.EnmSizeLimit.MaxNpcInteractRecordLen)
            throw new ResourceException("P_NPCInteractDispatchTable.json", "NPC catalog exceeds protocol record capacity");

        foreach (var row in _interactions.Values)
        {
            if (row.CompendiumList.Any(id => !_entries.TryGetValue(id, out var entry) || entry.ContentType != CompendiumKind.Gossip))
                throw new ResourceException("P_NPCInteractDispatchTable.json", $"NPC {row.Id} references unknown gossip");

            if (row.DropId == 0) _interactionRewards[row.Id] = [];
            else if (data.PDropTableSystem.Values.SingleOrDefault(drop => drop.Id == row.DropId) is
                     { SubDrops.Count: 0, DropGroupId.Count: 0 } drop)
            {
                var rewards = RewardStrings.Parse(drop.Id, drop.FixedDrop);
                if (rewards.All(item => data.Items.Exists(item.ItemId))) _interactionRewards[row.Id] = rewards;
            }
        }
        _awards = data.PCompendiumAwardTable.Values.ToDictionary(row => row.Id);
        _districts = data.PUrbanMemoryTable.Values.ToDictionary(row => row.Id);
        _levels = data.PUrbanMemoryLevelGroupTable.Values.ToDictionary(row => (row.UrbanMemoryId, row.UrbanMemoryLevel));
        _gates = data.PUrbanMemoryLevelGroupTable.Values.ToDictionary(row => row.Id);
        _observations = data.PObserveCollectionTable.Values.ToDictionary(row => row.Id);

        _observationRewards = _observations.Values.ToDictionary(row => row.Id, row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(row.Id,
            row.RewardItem.SelectMany(value => value.Split('&'))));

        _levelRewards = _levels.ToDictionary(pair => pair.Key,
            pair => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(checked((uint)pair.Value.Id), pair.Value.LevelRewardItem));

        _compendiumRewards =
            _awards.Values.ToDictionary(row => row.Id, row => (IReadOnlyList<ItemGrant>)RewardStrings.Parse(row.Id, row.Award));

        var coreTemplates = data.PCollectionTable.Values
            .Where(row => _districts.Values.Any(district => district.SubmitItemGroup.Contains(row.DropCoreCollectionId)))
            .Select(row => row.Id).ToHashSet();

        _coreInstances = data.PWorldCollectObjTable.Values.Where(row => coreTemplates.Contains(row.TemplateId)).Select(row => row.Id)
            .ToHashSet();

        if (_entries.Values.Any(row =>
                !_types.ContainsKey(row.CompendiumTypeId) || !Enum.IsDefined(row.ContentType) || row.ContentParam.Count == 0)
            || _levels.Values.Any(row => !_districts.ContainsKey(row.UrbanMemoryId) || row.UrbanMemoryLevel == 0 || row.LevelExp == 0)
            || _observations.Values.Any(row => !Enum.IsDefined(row.ObserveCollectionType) || row.ObserveExp.Count is not (0 or 2)
                                                                                          || row.UrbanMemoryLevelGroupId != 0 &&
                                                                                          !_gates.ContainsKey(row.UrbanMemoryLevelGroupId)
                                                                                          || row.ObserveExp.Count == 2 &&
                                                                                          !_districts.ContainsKey(row.ObserveExp[0]))
            || _observationRewards.Values.Concat(_levelRewards.Values).Concat(_compendiumRewards.Values).SelectMany(items => items)
                .Any(item => !data.Items.Exists(item.ItemId))
            || _districts.Values.Any(row => row.ItemExp == 0 || row.SubmitItemGroup.Any(item => !data.Items.Exists(item))))
            throw new ResourceException("Memory catalogs", "invalid collection, progression or reward definitions");

        foreach (var district in _districts.Keys)
            if (_levels.Values.Where(row => row.UrbanMemoryId == district).OrderBy(row => row.UrbanMemoryLevel)
                .Where((row, index) => row.UrbanMemoryLevel != index + 1).Any())
                throw new ResourceException("P_UrbanMemoryLevelGroupTable.json", "non-contiguous district level ladder");
    }

    public IReadOnlyCollection<PCompendiumContentTable> Entries => _entries.Values;
    public PNpcInteractDispatchTable? Interaction(ulong id) => _interactions.GetValueOrDefault(id);
    public IReadOnlyList<ItemGrant>? InteractionRewards(ulong id) => _interactionRewards.GetValueOrDefault(id);
    public IReadOnlyCollection<PUrbanMemoryTable> Districts => _districts.Values;
    public IReadOnlyCollection<PObserveCollectionTable> Observations => _observations.Values;
    public PCompendiumContentTable? Entry(uint id) => _entries.GetValueOrDefault(id);
    public bool HasType(CompendiumKind type) => _types.Values.Any(row => row.CompendiumType == type);
    public CompendiumKind Kind(PCompendiumContentTable row) => _types[row.CompendiumTypeId].CompendiumType;
    public PCompendiumAwardTable? Award(uint id) => _awards.GetValueOrDefault(id);

    public IReadOnlyList<PCompendiumAwardTable> Awards(CompendiumKind type) =>
        _awards.Values.Where(row => row.CompendiumId == type).OrderBy(row => row.Id).ToArray();

    public PUrbanMemoryTable? District(uint id) => _districts.GetValueOrDefault(id);
    public PUrbanMemoryLevelGroupTable? Level(uint district, uint level) => _levels.GetValueOrDefault((district, level));
    public uint MaxLevel(uint district) => _levels.Keys.Where(key => key.District == district).Select(key => key.Level).DefaultIfEmpty().Max();
    public PObserveCollectionTable? Observation(uint id) => _observations.GetValueOrDefault(id);
    public PUrbanMemoryLevelGroupTable? Gate(ulong id) => _gates.GetValueOrDefault(id);
    public bool IsBook(uint item) => _entries.Values.Any(row => row.ContentType == CompendiumKind.Book && row.ContentParam.Contains(item));
    public bool IsCoreInstance(ulong id) => _coreInstances.Contains(id);
    public IReadOnlyList<ItemGrant> ObservationRewards(uint id) => _observationRewards[id];
    public IReadOnlyList<ItemGrant> LevelRewards(uint district, uint level) => _levelRewards[(district, level)];
    public IReadOnlyList<ItemGrant> CompendiumRewards(uint id) => _compendiumRewards[id];
}
