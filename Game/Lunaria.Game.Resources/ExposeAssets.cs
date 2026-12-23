using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public readonly record struct ExposeBattleConfig(ulong BattleId, uint Weight);

public sealed record ExposeNpcGroupConfig(
    ulong NpcGroupId,
    IReadOnlyList<ExposeBattleConfig> Battles
);

public sealed record MissingExposeGroup(ulong SubregionId, ulong NpcGroupId);
public readonly record struct ExposeLimitConfig(uint MapCfgId, uint LimitCount);

public sealed class ExposeAssets
{
    private const string SubregionFile = "P_SubRegionNPCGroup.json";
    private const string BattleFile = "P_NPCGroupEnterBattle.json";
    private const string LineLimitFile = "P_LineMonsterLimitData.json";
    private const string RegionLimitFile = "P_RegionMonsterLimitData.json";

    private readonly Dictionary<ulong, IReadOnlyList<ExposeNpcGroupConfig>> _subregions = [];
    private readonly Dictionary<ulong, ExposeLimitConfig> _lineLimits = [];
    private readonly Dictionary<ulong, ExposeLimitConfig> _regionLimits = [];
    private readonly List<MissingExposeGroup> _missingGroups = [];

    public IReadOnlyList<MissingExposeGroup> MissingGroups => _missingGroups;

    public ExposeAssets(
        IReadOnlyDictionary<string, PSubRegionNPCGroup> subregions,
        IReadOnlyDictionary<string, PNPCGroupEnterBattle> battles,
        IReadOnlyDictionary<string, CNPCGroupTable> npcGroups,
        IReadOnlyDictionary<string, PLineMonsterLimitData> lineLimits,
        IReadOnlyDictionary<string, PRegionMonsterLimitData> regionLimits,
        IReadOnlyDictionary<string, CWorldData> worlds,
        IReadOnlyDictionary<string, PSubRegionTable> subregionCatalog
    )
    {
        if (subregions.Count == 0)
            throw new ResourceException(SubregionFile, "p_subregionnpcgroup has no rows");

        if (battles.Count == 0)
            throw new ResourceException(BattleFile, "p_npcgroupenterbattle has no rows");

        var knownNpcGroups = npcGroups.Values.Select(row => row.Id).ToHashSet();
        var referencedNpcGroups = subregions.Values.SelectMany(row => row.NpcGroupIdList).ToHashSet();
        var battlesByGroup = new Dictionary<ulong, IReadOnlyList<ExposeBattleConfig>>();

        foreach (var row in battles.Values.Where(row => referencedNpcGroups.Contains(row.NpcGroupId)))
        {
            if (row.NpcGroupId == 0 || !knownNpcGroups.Contains(row.NpcGroupId))
                throw new ResourceException(BattleFile,
                    $"row {row.Id} references an unknown NPC group {row.NpcGroupId}");

            var parsed = row.EnterBattleList.Select(value => ParseBattle(row.Id, value)).ToArray();

            if (parsed.Length == 0)
                throw new ResourceException(BattleFile, $"row {row.Id} has no enter battles");

            if (!battlesByGroup.TryAdd(row.NpcGroupId, parsed))
                throw new ResourceException(BattleFile,
                    $"multiple rows describe NPC group {row.NpcGroupId}");
        }

        foreach (var row in subregions.Values)
            AddSubregion(row, knownNpcGroups, battlesByGroup);

        var knownWorlds = worlds.Values.Select(row => row.Id).ToHashSet();
        var knownSubregions = subregionCatalog.Values.Select(row => row.Id).ToHashSet();
        LoadLineLimits(lineLimits, knownWorlds);
        LoadRegionLimits(regionLimits, knownWorlds, knownSubregions);
    }

    private void LoadLineLimits(
        IReadOnlyDictionary<string, PLineMonsterLimitData> lineLimits,
        IReadOnlySet<ulong> knownWorlds
    )
    {
        if (lineLimits.Count == 0)
            throw new ResourceException(LineLimitFile, "p_linemonsterlimitdata has no rows");

        foreach (var row in lineLimits.Values)
        {
            if (row.Id == 0 || row.MapCfgId == 0 || row.LimitCount == 0)
                throw new ResourceException(LineLimitFile, $"line limit row {row.Id} is unusable");

            if (!knownWorlds.Contains(row.MapCfgId))
                throw new ResourceException(LineLimitFile,
                    $"line limit row {row.Id} references unknown world {row.MapCfgId}");

            if (!_lineLimits.TryAdd(row.Id, new ExposeLimitConfig(row.MapCfgId, row.LimitCount)))
                throw new ResourceException(LineLimitFile, $"duplicate line limit {row.Id}");
        }
    }

    private void LoadRegionLimits(
        IReadOnlyDictionary<string, PRegionMonsterLimitData> regionLimits,
        IReadOnlySet<ulong> knownWorlds,
        IReadOnlySet<ulong> knownSubregions
    )
    {
        if (regionLimits.Count == 0)
            throw new ResourceException(RegionLimitFile, "p_regionmonsterlimitdata has no rows");

        foreach (var row in regionLimits.Values)
        {
            if (row.Id == 0 || row.MapCfgId == 0 || row.LimitCount == 0)
                throw new ResourceException(RegionLimitFile, $"region limit row {row.Id} is unusable");

            if (!knownWorlds.Contains(row.MapCfgId))
                throw new ResourceException(RegionLimitFile,
                    $"region limit row {row.Id} references unknown world {row.MapCfgId}");

            if (!knownSubregions.Contains(row.Id))
                throw new ResourceException(RegionLimitFile,
                    $"region limit row {row.Id} references unknown subregion {row.Id}");

            if (!_regionLimits.TryAdd(row.Id, new ExposeLimitConfig(row.MapCfgId, row.LimitCount)))
                throw new ResourceException(RegionLimitFile, $"duplicate region limit {row.Id}");
        }
    }

    private void AddSubregion(
        PSubRegionNPCGroup row,
        IReadOnlySet<ulong> knownNpcGroups,
        IReadOnlyDictionary<ulong, IReadOnlyList<ExposeBattleConfig>> battlesByGroup
    )
    {
        if (row.Id == 0 || row.NpcGroupIdList.Count == 0)
            throw new ResourceException(SubregionFile, $"subregion row {row.Id} is unusable");

        if (row.NpcGroupIdList.Distinct().Count() != row.NpcGroupIdList.Count)
            throw new ResourceException(SubregionFile, $"subregion {row.Id} repeats an NPC group");

        var groups = new List<ExposeNpcGroupConfig>();

        foreach (var groupId in row.NpcGroupIdList)
        {
            // Native region data includes an ID absent from both the NPC catalog and its encounter table.
            if (!knownNpcGroups.Contains(groupId) && !battlesByGroup.ContainsKey(groupId))
            {
                _missingGroups.Add(new MissingExposeGroup(row.Id, groupId));
                continue;
            }

            if (!battlesByGroup.TryGetValue(groupId, out var groupBattles))
                throw new ResourceException(SubregionFile,
                    $"subregion {row.Id} references NPC group {groupId} with no battle row");

            groups.Add(new ExposeNpcGroupConfig(groupId, groupBattles));
        }

        if (!_subregions.TryAdd(row.Id, groups))
            throw new ResourceException(SubregionFile, $"duplicate subregion {row.Id}");
    }

    public int SubregionCount => _subregions.Count;
    public int LineLimitCount => _lineLimits.Count;
    public int RegionLimitCount => _regionLimits.Count;

    public IReadOnlyList<ExposeNpcGroupConfig>? ForSubregion(ulong subregion) =>
        _subregions.GetValueOrDefault(subregion);

    public ExposeLimitConfig? LineLimit(ulong lineId) =>
        _lineLimits.TryGetValue(lineId, out var limit) ? limit : null;

    public ExposeLimitConfig? RegionLimit(ulong regionId) =>
        _regionLimits.TryGetValue(regionId, out var limit) ? limit : null;

    private static ExposeBattleConfig ParseBattle(ulong rowId, string value)
    {
        var parts = value.Split(separator: ',', StringSplitOptions.TrimEntries);

        if (parts.Length != 2
            || !ulong.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var battleId)
            || !uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var weight)
            || battleId == 0)
        {
            throw new ResourceException(BattleFile, $"row {rowId} has malformed enter battle '{value}'");
        }
        return new ExposeBattleConfig(battleId, weight);
    }
}
