using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class HouseAssets
{
    private readonly Dictionary<uint, PHouseTable> _houses;
    private readonly Dictionary<uint, CHouseTable> _client;
    private readonly Dictionary<(uint Group, uint Level), PHouseLevelTable> _levels;
    private readonly Dictionary<uint, PHouseGradeTable> _grades;
    private readonly Dictionary<uint, PHouseGroupTable> _groups;
    private readonly Dictionary<uint, PHouseTargetTable[]> _targets;
    private readonly Dictionary<HouseCommType, uint> _constants;
    private readonly Dictionary<ulong, uint[]> _regionalHouses;

    internal HouseAssets(GameData data)
    {
        _houses = data.PHouseTable.Values.ToDictionary(row => row.Id);
        _client = data.CHouseTable.Values.ToDictionary(row => row.Id);
        _levels = data.PHouseLevelTable.Values.ToDictionary(row => (row.GroupId, row.Level));
        _grades = data.PHouseGradeTable.Values.ToDictionary(row => row.Id);
        _groups = data.PHouseGroupTable.Values.ToDictionary(row => row.Id);
        _targets = data.PHouseTargetTable.Values.GroupBy(row => row.GroupId).ToDictionary(group => group.Key, group => group.ToArray());
        _constants = data.PHouseCommTable.Values.ToDictionary(row => row.Key, row => row.Value);
        var zones = data.CHouseZone.Values.ToDictionary(row => row.Id);

        // The client only visits blocks reached through an exported zone.
        _regionalHouses = data.CHouseBlock.Values.Where(block => zones.ContainsKey(block.ZoneId))
            .GroupBy(block => zones[block.ZoneId].MapId)
            .ToDictionary(group => group.Key, group => group.SelectMany(block => block.HouseGroup)
                .Where(id => _houses[id].HouseType != HouseType.Interior).Distinct().ToArray());

        foreach (var constant in Enum.GetValues<HouseCommType>())
            if (!_constants.ContainsKey(constant) || _constants[constant] == 0)
                throw new ResourceException("P_HouseCommTable.json", $"missing or zero constant {constant}");

        Shop = new HouseShopAssets(data, _constants[HouseCommType.MaxShopMemberLevel],
            _constants[HouseCommType.FreeShopRefreshes], _constants[HouseCommType.ShopExperienceCoefficient]);

        foreach (var house in _houses.Values.Where(house => house.LevelGroup != 0))
        {
            if (MaxLevel(house.LevelGroup) == 0)
                throw new ResourceException("P_HouseLevelTable.json", $"missing group {house.LevelGroup}");

            for (uint level = 1; level <= MaxLevel(house.LevelGroup); level++)
                if (Level(house.LevelGroup, level) is null)
                    throw new ResourceException("P_HouseLevelTable.json", $"missing group {house.LevelGroup} level {level}");
        }

        foreach (var group in _groups.Values)
        {
            if (Targets(group.Id).Count == 0)
                throw new ResourceException("P_HouseTargetTable.json", $"group {group.Id} has no targets");

            // These columns are empty in the recovered 1.0 export.
            if (group.FindHouse != 0 || group.TaskId != 0 || group.AttributeReward.Count != 0)
                throw new ResourceException("P_HouseGroupTable.json", $"group {group.Id} requires unsupported side effects");

            foreach (var reward in Rewards(group.Id))
                if (data.Items.Get(reward.ItemId) is null)
                    throw new ResourceException("P_HouseGroupTable.json", $"group {group.Id} rewards missing item {reward.ItemId}");
        }

        for (uint grade = 1; grade <= MaxSystemLevel; grade++)
            if (!_grades.ContainsKey(grade))
                throw new ResourceException("P_HouseGradeTable.json", $"missing system level {grade}");
    }

    public IReadOnlyCollection<PHouseTable> All => _houses.Values;
    public HouseShopAssets Shop { get; }
    public uint MaxSystemLevel => _constants[HouseCommType.MaxSystemLevel];
    public uint IncomeClaimCooldown => _constants[HouseCommType.IncomeClaimCooldown];
    public uint IncomeLimitSeconds => _constants[HouseCommType.IncomeLimitSeconds];
    public PHouseTable? Get(uint id) => _houses.GetValueOrDefault(id);
    public CHouseTable? Client(uint id) => _client.GetValueOrDefault(id);
    public uint MaxLevel(uint group) => _levels.Keys.Where(key => key.Group == group).Select(key => key.Level).DefaultIfEmpty().Max();
    public PHouseLevelTable? Level(uint group, uint level) => _levels.GetValueOrDefault((group, level));
    public PHouseLevelTable? LevelForHouse(uint id, uint level) => Get(id) is {} house ? Level(house.LevelGroup, level) : null;
    public PHouseGradeTable? Grade(uint level) => _grades.GetValueOrDefault(level);
    public uint FirstTargetGroup => _groups.Keys.Min();
    public uint NextTargetGroup(uint id) => _groups.Keys.Where(key => key > id).Order().FirstOrDefault();
    public IReadOnlyList<PHouseTargetTable> Targets(uint group) => _targets.GetValueOrDefault(group) ?? [];
    public IReadOnlyList<uint> RegionalHouses(ulong map) => _regionalHouses.GetValueOrDefault(map) ?? [];
    public IReadOnlyList<uint> IndependentTargetGroups => _targets.Keys.Where(id => !_groups.ContainsKey(id)).Order().ToArray();

    public IReadOnlyList<ItemGrant> Rewards(uint group) => _groups[group].ItemReward.Select(value => {
        var parts = value.Split('=');

        if (parts.Length != 2 || !uint.TryParse(parts[0], out var item) || !uint.TryParse(parts[1], out var count) || count == 0)
            throw new ResourceException("P_HouseGroupTable.json", $"invalid reward {value}");

        return new ItemGrant(item, count);
    }).ToArray();

    public uint IncomePerMinute(uint id, uint level)
    {
        var house = _houses[id];
        return house.HouseType == HouseType.Surround ? house.BaseIncome : LevelForHouse(id, level)?.BaseIncome ?? 0;
    }

    public IReadOnlyList<uint> Attributes(uint id, uint level)
    {
        var house = _houses[id];
        return LevelForHouse(id, level)?.Attribute ?? house.Attribute;
    }
}
