using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record ButlerSkillCost(IReadOnlyList<ItemGrant> Items, IReadOnlyList<(int MoneyType, long Amount)> Money);
public sealed record DefaultFurniturePlacement(uint Slot, uint Item);
public sealed record ButlerPeriodicRule(uint IntervalSeconds, uint StorageSeconds, uint DropId, uint Amount);
public sealed record ButlerDungeonRule(IReadOnlyList<uint> DungeonTypes, uint Count);

public sealed partial class ButlerAssets
{
    private readonly Dictionary<uint, PHouseInteriorButlerTable> _houses;
    private readonly Dictionary<uint, PHouseInteriorButlerSkillTable[]> _groups;
    private readonly Dictionary<uint, ButlerSkillCost> _costs;
    private readonly Dictionary<uint, PHouseInteriorTable> _interiors;
    private readonly Dictionary<uint, AttributeModifier> _modifiers = [];
    private readonly Dictionary<uint, IReadOnlyList<ItemGrant>> _drops = [];
    private readonly ButlerRewardAssets _rewardPools;
    private readonly Dictionary<uint, IReadOnlyList<DefaultFurniturePlacement>> _defaultFurniture = [];

    internal ButlerAssets(GameData data, AttributeColumns columns, string rewardPath)
    {
        _rewardPools = new(rewardPath, data.Items);
        _interiors = data.PHouseInteriorTable.Values.ToDictionary(row => row.HouseId);
        var maps = data.PHomeDecorationMapTable.Values.ToDictionary(row => row.Id);
        var slots = data.PHomeDecorationSlotTable.Values.ToDictionary(row => row.Id);
        var furniture = data.PHomeDecorationItemTable.Values.Select(row => row.Id).ToHashSet();

        foreach (var interior in _interiors.Values)
        {
            var placements = maps[interior.Id].SlotIds.Select(id => slots[id])
                .Where(slot => !slot.MountType.Contains(HomeDecorationMountType.AIButler) && slot.DefaultDecorationItemId != 0).ToArray();

            if (placements.Any(slot => !furniture.Contains(slot.DefaultDecorationItemId)))
                throw new ResourceException("P_HomeDecorationSlotTable.json", $"missing default furniture for house {interior.HouseId}");

            _defaultFurniture[interior.HouseId] =
                placements.Select(slot => new DefaultFurniturePlacement(slot.Id, slot.DefaultDecorationItemId)).ToArray();
        }
        _houses = data.PHouseInteriorButlerTable.Values.ToDictionary(row => row.HouseId);

        _groups = data.PHouseInteriorButlerSkillTable.Values.GroupBy(row => row.SkillGroup)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.SkillLevel).ToArray());

        if (_houses.Count == 0 || _groups.Count == 0 || !RidingGroups.Any())
            throw new ResourceException("P_HouseInteriorButlerSkillTable.json", "missing butler riding-skill definitions");

        foreach (var (group, rows) in _groups)
        {
            if (group == 0 || rows.Where((row, index) => row.SkillLevel != index + 1 || row.SkillEffectType != rows[0].SkillEffectType).Any())
                throw new ResourceException("P_HouseInteriorButlerSkillTable.json", $"invalid skill levels at group {group}");
        }

        foreach (var house in _houses.Values)
        {
            if (!data.PHouseTable.Values.Any(row => row.Id == house.HouseId)
                || house.SkillGroupIdList.Count != house.SkillGroupLevelCapList.Count
                || house.SkillGroupIdList.Distinct().Count() != house.SkillGroupIdList.Count
                || house.SkillGroupIdList.Any(group => !_groups.ContainsKey(group)))
                throw new ResourceException("P_HouseInteriorButlerTable.json", $"invalid butler house {house.HouseId}");
        }
        RestoreWeeklyDungeonSkill();
        IndexHouseCaps();

        _costs = _groups.Values.SelectMany(rows => rows).ToDictionary(row => row.Id, row => new ButlerSkillCost(
            RewardStrings.Parse(row.Id, row.Cost),
            RewardStrings.Parse(row.Id, row.CostMoney).Select(cost => ((int)cost.ItemId, (long)cost.Count)).ToArray()));

        foreach (var cost in _costs.Values)
            if (cost.Items.Any(item => !data.Items.Exists(item.ItemId)) ||
                cost.Money.Any(price => !Enum.IsDefined((MoneyType)price.MoneyType)))
                throw new ResourceException("P_HouseInteriorButlerSkillTable.json", "invalid skill cost item or currency");

        foreach (var row in RidingGroups.SelectMany(group => _groups[group]))
            if (row.SkillEffectParam.Count != 1 ||
                !uint.TryParse(row.SkillEffectParam[0], NumberStyles.None, CultureInfo.InvariantCulture, out _))
                throw new ResourceException("P_HouseInteriorButlerSkillTable.json", $"invalid riding-cost tier at {row.Id}");

        IndexSkillParameters();
        foreach (var row in _groups.Values.SelectMany(rows => rows))
        {
            if (row.SkillEffectType is ButlerSkillEffect.GainItem or ButlerSkillEffect.ButlerAffinity or ButlerSkillEffect.ButlerExp
                && (Periodic(row).IntervalSeconds == 0 || Periodic(row).StorageSeconds < Periodic(row).IntervalSeconds))
                throw new ResourceException("P_HouseInteriorButlerSkillTable.json", $"invalid periodic rule {row.Id}");

            if (row.SkillEffectType == ButlerSkillEffect.AddAttribute)
                _modifiers[row.Id] = columns.Parse(row.SkillEffectParam.First(),
                    int.Parse(row.SkillEffectParam.Last(), CultureInfo.InvariantCulture));
            if (row.SkillEffectType != ButlerSkillEffect.GainItem) continue;

            var dropId = Periodic(row).DropId;
            var rewards = data.SystemDrops.FixedRewards(dropId);

            if (rewards is not { Count: > 0 })
            {
                if (!_rewardPools.Exists(dropId))
                    throw new ResourceException("butler-rewards.json", $"missing periodic payout {dropId}");

                continue;
            }
            _drops[row.Id] = rewards;

            if (_drops[row.Id].Any(item => !data.Items.Exists(item.ItemId)))
                throw new ResourceException("P_DropTable_System.json", $"invalid periodic payout {dropId}");
        }
    }

    private void RestoreWeeklyDungeonSkill()
    {
        const uint starterResidence = 100100221;
        const uint weeklyDungeonGroup = 3;

        if (!_houses.TryGetValue(starterResidence, out var house)
            || Skill(weeklyDungeonGroup, 1)?.SkillEffectType != ButlerSkillEffect.WeeklyDungeon
            || _houses.Values.Any(row => row.SkillGroupIdList.Contains(weeklyDungeonGroup))) return;

        // The bundled catalog defines this bonus without assigning it to a residence.
        _houses[starterResidence] = house with {
            SkillGroupIdList = [.. house.SkillGroupIdList, weeklyDungeonGroup],
            SkillGroupLevelCapList = [.. house.SkillGroupLevelCapList, 1]
        };
    }

    public IEnumerable<uint> RidingGroups => _groups.Where(pair => pair.Value[0].SkillEffectType == ButlerSkillEffect.HorseRidingCostReduce)
        .Select(pair => pair.Key).Order();
    public IEnumerable<uint> Groups => _groups.Keys.Order();
    public IEnumerable<EventRequirement> Requirements => _groups.Values.SelectMany(rows => rows)
        .Where(row => row.SubType != 0 && row.NeedCount != 0).Select(row => new EventRequirement(row.SubType, row.NeedCount, row.Args));
    public bool HasHouse(uint id) => _houses.ContainsKey(id);

    public PHouseInteriorButlerSkillTable? Skill(uint group, uint level) =>
        _groups.TryGetValue(group, out var rows) && level > 0 && level <= rows.Length ? rows[(int)level - 1] : null;

    public ButlerSkillCost Cost(uint group, uint level) => _costs[Skill(group, level)!.Id];
    public bool Supports(uint group) => _groups.ContainsKey(group);

    public uint MaxWeeklyDungeonBonus(uint dungeonType) => _groups.Values.SelectMany(rows => rows)
        .Where(row => row.SkillEffectType == ButlerSkillEffect.WeeklyDungeon)
        .Select(DungeonRule).Where(rule => rule.DungeonTypes.Contains(dungeonType))
        .Select(rule => rule.Count).DefaultIfEmpty().Max();

    public IEnumerable<uint> Houses => _houses.Keys.Order();
    public PHouseInteriorTable? Interior(uint house) => _interiors.GetValueOrDefault(house);
    public AttributeModifier Modifier(uint skillId) => _modifiers[skillId];

    public IReadOnlyList<ItemGrant> PeriodicItems(PHouseInteriorButlerSkillTable row, ulong cycles, Random random)
    {
        if (_drops.TryGetValue(row.Id, out var fixedItems))
            return fixedItems.Select(item => new ItemGrant(item.ItemId, checked((uint)(item.Count * cycles * Periodic(row).Amount))))
                .ToArray();

        var rewards = new List<ItemGrant>();
        var rule = Periodic(row);
        var rolls = checked(cycles * rule.Amount);
        for (ulong index = 0; index < rolls; index++) rewards.Add(_rewardPools.Roll(rule.DropId, random));
        return rewards;
    }

    private static uint Parse(string value) => uint.Parse(value, CultureInfo.InvariantCulture);
    public uint ScalarValue(PHouseInteriorButlerSkillTable row) => _scalarRules[row.Id];

    public ButlerPeriodicRule Periodic(PHouseInteriorButlerSkillTable row) => _periodicRules[row.Id];
    public ButlerDungeonRule DungeonRule(PHouseInteriorButlerSkillTable row) => _dungeonRules[row.Id];

    private static ButlerPeriodicRule ParsePeriodic(PHouseInteriorButlerSkillTable row) => row.SkillEffectParam switch {
        [var interval, var storage, var drop, var amount] => new(Parse(interval), Parse(storage), Parse(drop), Parse(amount)),
        [var interval, var storage, var amount] => new(Parse(interval), Parse(storage), 0, Parse(amount)),
        _ => throw new ResourceException("P_HouseInteriorButlerSkillTable.json", $"invalid periodic parameters at {row.Id}")
    };

    private static ButlerDungeonRule ParseDungeonRule(PHouseInteriorButlerSkillTable row) =>
        new(row.SkillEffectParam.SkipLast(1).Select(Parse).ToArray(), Parse(row.SkillEffectParam.Last()));

    public uint HouseCap(uint house, uint group) => _houseCaps.GetValueOrDefault((house, group));
    public IReadOnlyList<DefaultFurniturePlacement> DefaultFurniture(uint house) => _defaultFurniture[house];

    public uint Cap(uint group, Func<uint, bool> owned)
    {
        uint cap = 0;

        foreach (var house in _capsByGroup.GetValueOrDefault(group) ?? [])
            if (owned(house.House)) cap = Math.Max(cap, house.Level);
        return cap;
    }

    public uint Maximum(uint group) => (uint)(_groups.GetValueOrDefault(group)?.Length ?? 0);
}
