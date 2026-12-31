using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

/// <summary>Type determines whether ParamId lists POI tasks, collections, teleports, or creature growth IDs.</summary>
public sealed record RegionSequence(uint Id, uint Type, IReadOnlyList<ulong> ParamId, uint ParamNum, RegionCountMode CountMode);

public sealed class RegionProgressAssets
{
    private readonly Dictionary<ulong, uint> _regionOf = [];
    private readonly Dictionary<uint, PRegionTable> _regions = [];
    private readonly Dictionary<uint, PRegionProgressTypeRegistTable> _registByType = [];
    private readonly Dictionary<uint, PRegionRewardDataTable> _rewardData = [];
    private readonly Dictionary<ulong, PRegionRewardTable> _rewards = [];
    private readonly Dictionary<(ulong SubRegion, uint Sequence), RegionSequence> _sequenceRows = [];
    private readonly Dictionary<ulong, List<uint>> _sequences = [];
    private readonly Dictionary<ulong, List<ulong>> _blockSubRegions = [];

    private readonly Dictionary<ulong, uint> _subRegionNames = [];
    private readonly PRegionalSecurityLevel[] _securityLevels;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _payouts = [];
    private readonly Dictionary<ulong, IReadOnlyList<PRegionRewardDataTable>> _orderedRewards = [];
    private IReadOnlyList<ulong> _trackedSubRegions = [];
    private IReadOnlyList<uint> _regionIds = [];

    public RegionProgressAssets(
        IReadOnlyDictionary<string, PRegionProgressTable> progress,
        IReadOnlyDictionary<string, PRegionRewardTable> rewards,
        IReadOnlyDictionary<string, PRegionRewardDataTable> rewardData,
        IReadOnlyDictionary<string, PRegionSequenceTable> sequences,
        IReadOnlyDictionary<string, PSubRegionTable> subRegions,
        IReadOnlyDictionary<string, PRegionTable> regions,
        IReadOnlyDictionary<string, PRegionProgressTypeRegistTable> regist,
        IReadOnlyDictionary<string, CSubRegionConfigReadTarget> readTargets,
        IReadOnlyDictionary<string, PRegionProgressTableMorgue> morgueProgress,
        IReadOnlyDictionary<string, PRegionProgressTableFour> fourProgress,
        IReadOnlyDictionary<string, PRegionProgressTableDayfair> dayfairProgress,
        IReadOnlyDictionary<string, PRegionSequenceTableMorgue> morgueSequences,
        IReadOnlyDictionary<string, PRegionSequenceTableFour> fourSequences,
        IReadOnlyDictionary<string, PRegionSequenceTableDayfair> dayfairSequences,
        IReadOnlyDictionary<string, PCollectionSubRegionMapping> collectionBlocks,
        ItemAssets items,
        IEnumerable<PRegionalSecurityLevel> securityLevels
    )
    {
        _securityLevels = securityLevels.OrderBy(row => row.SafetyVal).ToArray();

        if (_securityLevels.Length == 0 || _securityLevels[0].SafetyVal != 0)
            throw new ResourceException("P_RegionalSecurityLevel.json", "security levels need a zero-progress starting tier");

        foreach (var row in collectionBlocks.Values)
        {
            _blockSubRegions[row.Id] = row.SubRegionList;
        }

        foreach (var row in rewards.Values)
        {
            _rewards[row.Id] = row;
        }

        foreach (var row in rewardData.Values)
        {
            _rewardData[row.Id] = row;

            if (row.RewardId.Count != row.RewardNum.Count || row.RewardId.Count == 0)
                throw new ResourceException("P_RegionRewardDataTable.json", $"reward {row.Id} has invalid item/count columns");

            _payouts[row.Id] = row.RewardId.Select((id, index) => new ItemGrant(
                items.Exists(id) ?
                    id :
                    items.CurrencyItemFor(checked((int)id))
                    ?? throw new ResourceException("P_RegionRewardDataTable.json", $"reward {row.Id} has unknown item {id}"),
                row.RewardNum[index])).ToArray();
        }

        foreach (var row in regist.Values)
        {
            _registByType[row.SequenceType] = row;
        }

        foreach (var row in subRegions.Values)
        {
            _subRegionNames[row.Id] = (uint)row.SubRegionName;
        }

        foreach (var row in regions.Values)
        {
            _regions[row.Id] = row;

            foreach (var subRegion in row.SubRegionId)
            {
                _regionOf[subRegion] = row.Id;
            }
        }

        if (_rewardData.Count == 0)
            throw new ResourceException("P_RegionRewardDataTable.json", "p_regionrewarddatatable has no rows");

        if (_regions.Count == 0)
            throw new ResourceException("P_RegionTable.json", "p_regiontable has no rows");

        if (_registByType.Count == 0)
            throw new ResourceException("P_RegionProgressTypeRegistTable.json", "p_regionprogresstyperegisttable has no rows");

        foreach (var target in readTargets.Values)
        {
            var progressRows = target.RegionProgressSheet switch {
                "P_RegionProgressTable_Morgue" => morgueProgress.Values.Select(row => (row.Id, Sequences: row.SequenceId)),
                "P_RegionProgressTable_Four" => fourProgress.Values.Select(row => (row.Id, row.SequenceId)),
                "P_RegionProgressTable_Dayfair" => dayfairProgress.Values.Select(row => (row.Id, row.SequenceId)),
                _ => []
            };

            foreach (var (id, sequenceIds) in progressRows)
            {
                _sequences[id] = [.. sequenceIds];
            }

            void Sheet<TSequence>(IReadOnlyDictionary<string, TSequence> rows, Func<TSequence, RegionSequence> map)
                where TSequence : TableRow
            {
                foreach (var row in rows.Values)
                {
                    var sequence = map(row);
                    _sequenceRows[(target.Id, sequence.Id)] = sequence;
                }
            }

            switch (target.RegionSequenceSheet)
            {
                case "P_RegionSequenceTable_Morgue":
                    Sheet(morgueSequences, row => new RegionSequence(row.Id, row.Type, row.ParamId, row.ParamNum, row.CountMode));
                    break;
                case "P_RegionSequenceTable_Four":
                    Sheet(fourSequences, row => new RegionSequence(row.Id, row.Type, row.ParamId, row.ParamNum, row.CountMode));
                    break;
                case "P_RegionSequenceTable_Dayfair":
                    Sheet(dayfairSequences, row => new RegionSequence(row.Id, row.Type, row.ParamId, row.ParamNum, row.CountMode));
                    break;
            }
        }

        foreach (var row in progress.Values)
        {
            _sequences.TryAdd(row.Id, [.. row.SequenceId]);
        }

        foreach (var row in sequences.Values)
        {
            _sequenceRows.TryAdd((SubRegionOfName((uint)row.SubRegionName), row.Id),
                new RegionSequence(row.Id, row.Type, row.ParamId.Select(id => (ulong)id).ToArray(), row.ParamNum.FirstOrDefault(),
                    RegionCountMode.Incremental));
        }

        foreach (var subRegionId in _rewards.Keys)
        {
            if (_regions.Values.Any(region => region.SubRegionId.Contains(subRegionId)) &&
                _sequences.TryGetValue(subRegionId, out var sequenceIds))
                foreach (var sequence in sequenceIds)
                {
                    if (!_sequenceRows.ContainsKey((subRegionId, sequence)))
                        throw new ResourceException(
                            "RegionSequenceSheets", $"subregion {subRegionId} references missing sequence {sequence}");

                    if (!_registByType.ContainsKey(_sequenceRows[(subRegionId, sequence)].Type))
                        throw new ResourceException(
                            "P_RegionProgressTypeRegistTable.json",
                            $"subregion {subRegionId} sequence {sequence} has unregistered type {_sequenceRows[(subRegionId, sequence)].Type}");
                }

            foreach (var reward in _rewards[subRegionId].Reward)
            {
                if (!_rewardData.ContainsKey(reward))
                    throw new ResourceException(
                        "P_RegionRewardDataTable.json", $"subregion {subRegionId} references missing reward {reward}");
            }
        }
        IndexCatalogs();
    }

    private void IndexCatalogs()
    {
        _trackedSubRegions = Array.AsReadOnly(_sequences.Keys.Order().ToArray());
        _regionIds = Array.AsReadOnly(_regions.Keys.Order().ToArray());
        foreach (var (subRegion, row) in _rewards)
            _orderedRewards[subRegion] = Array.AsReadOnly(row.Reward.Select(id => _rewardData[id])
                .OrderBy(reward => reward.PrograssValue).ToArray());
    }

    public IReadOnlyList<ulong> TrackedSubRegions => _trackedSubRegions;

    public IReadOnlyList<uint> Regions => _regionIds;

    public bool SubRegionExists(ulong id) => _sequences.ContainsKey(id);
    public IReadOnlyList<uint> Sequences(ulong id) => _sequences.GetValueOrDefault(id) ?? [];

    public RegionSequence? SequenceRow(ulong subRegionId, uint sequenceId) =>
        _sequenceRows.GetValueOrDefault((subRegionId, sequenceId));

    public PRegionProgressTypeRegistTable? RegistOf(uint type) => _registByType.GetValueOrDefault(type);

    public uint SecurityLevel(uint completionPercent) =>
        _securityLevels.Last(row => row.SafetyVal <= completionPercent).Id;

    public IReadOnlyList<ItemGrant> RewardsOf(uint rewardId) => _payouts[rewardId];

    /// <summary>Chest and resource objectives (P_CollectionTable registries) count gathers, not distinct templates.</summary>
    public bool CountsGathers(RegionSequence sequence) => RegistOf(sequence.Type)?.RegistType is 2 or 7;

    /// <summary>Sub-regions whose objectives a gather on this collection block counts for.</summary>
    public IReadOnlyList<ulong> SubRegionsOfBlock(ulong block) =>
        SubRegionExists(block) ? [block] : _blockSubRegions.GetValueOrDefault(block) ?? [];

    public IReadOnlyList<PRegionRewardDataTable> Rewards(ulong id) =>
        _orderedRewards.GetValueOrDefault(id) ?? [];

    public uint RegionOf(ulong subRegionId) => _regionOf.GetValueOrDefault(subRegionId);

    public IReadOnlyList<ulong> SubRegions(uint regionId) =>
        _regions.GetValueOrDefault(regionId)?.SubRegionId ?? [];

    /// <summary>Default sheets use SubRegionName text IDs. Per-map sheets use subregion IDs.</summary>
    private ulong SubRegionOfName(uint subRegionName)
    {
        foreach (var region in _regions.Values)
        foreach (var subRegion in region.SubRegionId)
        {
            if (_subRegionNames.TryGetValue(subRegion, out var name) && name == subRegionName)
                return subRegion;
        }
        return 0;
    }
}
