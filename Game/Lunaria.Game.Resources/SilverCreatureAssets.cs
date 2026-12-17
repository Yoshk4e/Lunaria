using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class SilverCreatureAssets
{
    private readonly Dictionary<uint, PSilverCreatureGrowthTable> _growth = [];
    private readonly Dictionary<uint, PSilverCreatureInstituteLevel> _levels;
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _rewards;
    private readonly Dictionary<uint, uint> _itemGrowth;
    private readonly Dictionary<uint, uint> _experienceItems;
    private readonly Dictionary<ulong, CSilverCreatureFightAttribute> _fight = [];
    private readonly AttributeColumns? _columns;

    public SilverCreatureAssets(GameData assets, AttributeColumns? columns = null)
    {
        var items = assets.Items;
        _columns = columns;
        foreach (var row in assets.CSilverCreatureFightAttribute.Values)
        {
            _fight[row.Id] = row;
        }

        foreach (var row in assets.PSilverCreatureGrowthTable.Values)
        {
            _growth[row.Id] = row;
        }

        if (_growth.Count == 0)
            throw new ResourceException("P_SilverCreatureGrowthTable.json", "p_silvercreaturegrowthtable has no rows");
        var config = assets.PSilverCreatureCommon.Values.ToDictionary(row => row.Key, row => row.Value);
        MaxInstituteLevel = config[SilverCreatureConstant.MaxInstituteLevel];
        InstituteId = config[SilverCreatureConstant.CurInstituteId];
        _levels = assets.PSilverCreatureInstituteLevel.Values.Where(row => row.InstituteId == InstituteId).ToDictionary(row => row.Level);
        _rewards = _levels.Values.ToDictionary(row => row.Level, row => RewardStrings.Parse(row.Id, row.Reward));
        for (uint level = 0; level <= MaxInstituteLevel; level++)
            if (!_levels.TryGetValue(level, out var row) || level > 0 && row.Exp == 0)
                throw new ResourceException("P_SilverCreatureInstituteLevel.json", $"missing or invalid institute level {level}");
        var creatureItems = assets.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.AddSilverCreature).ToArray();
        MissingGrowthItems = creatureItems.Where(row => row.Param.Count != 1 || !_growth.ContainsKey(row.Param[0]))
            .Select(row => row.Id).Order().ToArray();
        _itemGrowth = creatureItems.Where(row => !MissingGrowthItems.Contains(row.Id))
            .ToDictionary(row => row.Id, row => row.Param[0]);
        var experienceItems = assets.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.AddSilverCreatureInstituteExp).ToArray();
        foreach (var row in experienceItems)
            if (row.Param.Count != 1 || row.Param[0] == 0)
                throw new ResourceException("P_ItemTable.json", $"institute XP item {row.Id} needs one positive XP parameter");
        _experienceItems = experienceItems.ToDictionary(row => row.Id, row => row.Param[0]);
        foreach (var reward in _rewards.Values.SelectMany(reward => reward))
            if (!items.Exists(reward.ItemId))
                throw new ResourceException("P_SilverCreatureInstituteLevel.json", $"unknown reward item {reward.ItemId}");
    }

    public uint InstituteId { get; }
    public uint MaxInstituteLevel { get; }
    public IReadOnlyList<uint> MissingGrowthItems { get; }
    public uint? GrowthOfItem(uint item) => _itemGrowth.TryGetValue(item, out var id) ? id : null;
    public uint? InstituteExpOf(uint item) => _experienceItems.TryGetValue(item, out var exp) ? exp : null;
    public uint ExpForLevel(uint level) => _levels[level].Exp;
    public IReadOnlyList<ItemGrant> InstituteRewards(uint from, uint through) => _rewards.Where(pair => pair.Key > from && pair.Key <= through)
        .OrderBy(pair => pair.Key).SelectMany(pair => pair.Value).ToArray();
    public PSilverCreatureGrowthTable? Growth(uint itemId) => _growth.GetValueOrDefault(itemId);

    /// <summary>
    /// The level the client gives a silver creature (s_CSM_SC_SCData): Level + (world level - 1) * WorldLevelCoef from
    /// P_SilverCreatureGrowthTable.
    /// </summary>
    public uint LevelAt(uint silverCreatureId, uint worldLevel) =>
        _growth.GetValueOrDefault(silverCreatureId) is { } row
            ? row.Level + (Math.Max(worldLevel, 1) - 1) * row.WorldLevelCoef
            : 0;

    /// <summary>
    /// Fight attributes of a silver creature at a quality and level (C_SilverCreatureFightAttribute). Above the last
    /// level the table lists, the last one is used.
    /// </summary>
    public IReadOnlyList<AttributeModifier> FightAttributes(uint silverCreatureId, uint quality, uint level)
    {
        if (_columns is null || level == 0)
            return [];

        // The level takes the last two digits of the row ID.
        for (var at = Math.Min(level, 99u); at >= 1; at--)
        {
            if (_fight.GetValueOrDefault((ulong)silverCreatureId * 100000 + quality * 100UL + at) is { } row)
                return _columns.Of(row);
        }

        return [];
    }
}
