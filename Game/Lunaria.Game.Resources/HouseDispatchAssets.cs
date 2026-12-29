using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record HouseTimedOutput(uint EffectId, uint ItemId, uint Amount, int MoneyType, uint Cost, uint IntervalSeconds);
public sealed record HouseFragmentDrop(uint FragmentId, uint Count, uint Weight);

public sealed class HouseDispatchAssets
{
    private readonly Dictionary<uint, PHouseDispatchTable> _dispatch;
    private readonly Dictionary<uint, PHouseDispatchEffectTable> _effects;
    private readonly Dictionary<uint, PHouseCharacterTable[]> _characters;
    private readonly Dictionary<uint, PHouseGlobalEffectTable[]> _global;
    private readonly Dictionary<IntelConstant, uint> _constants;
    private readonly Dictionary<uint, PIntelLevel> _levels;
    private readonly Dictionary<uint, PHouseFragment> _fragments;
    private readonly Dictionary<uint, PHouseFragment> _fragmentsByHouse;
    private readonly Dictionary<uint, HouseFragmentDrop[]> _fragmentDrops = [];

    internal HouseDispatchAssets(GameData data)
    {
        _dispatch = data.PHouseDispatchTable.Values.ToDictionary(row => row.Id);
        _effects = data.PHouseDispatchEffectTable.Values.ToDictionary(row => row.Id);

        _characters = data.PHouseCharacterTable.Values.GroupBy(row => row.CharacterId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(row => row.Level).ToArray());
        _global = data.PHouseGlobalEffectTable.Values.GroupBy(row => row.CharaId).ToDictionary(group => group.Key, group => group.ToArray());
        _constants = data.PIntelCenterConfig.Values.ToDictionary(row => row.Key, row => uint.Parse(row.Value));
        _levels = data.PIntelLevel.Values.ToDictionary(row => row.IntelLevel);
        _fragments = data.PHouseFragment.Values.ToDictionary(row => row.Id);
        _fragmentsByHouse = _fragments.Values.ToDictionary(row => row.HouseId);

        foreach (var fragment in _fragments.Values)
        {
            if (fragment.Id == 0 || fragment.LimitNum == 0 || data.Houses.Get(fragment.HouseId)?.HouseType != HouseType.Intel
                || data.Items.Get(fragment.ItemId) is not { AutoUse: true, UseType: (int)ItemUseType.AddHouseFragment, Param: [var id] }
                || id != fragment.Id)
                throw new ResourceException("P_HouseFragment.json", $"Invalid fragment {fragment.Id}.");
        }

        foreach (var row in _dispatch.Values)
        {
            if (data.Houses.Get(row.Id) is null || row.SlotNum == 0)
                throw new ResourceException("P_HouseDispatchTable.json", $"invalid dispatch building {row.Id}");

            if (row.FindHouseList.Count != 0)
                throw new ResourceException("P_HouseDispatchTable.json", $"building {row.Id} has unsupported direct discovery drops");

            if (row.FragmentId.Count > 0)
                _fragmentDrops.Add(row.Id, row.FragmentId.Select(value => ParseFragmentDrop(row.Id, value)).ToArray());

            ValidateRewards(row.Id, DispatchRewards(row.Id), data.Items);
        }
        var intervals = new HashSet<uint>();

        foreach (var row in data.PHouseGlobalEffectTable.Values)
        {
            if (row.EffectTargetType != HouseEffectTarget.TimedItemOutput || row.EffectType != HouseEffectCondition.BuildingCategory)
                throw new ResourceException("P_HouseGlobalEffectTable.json", $"unsupported effect {row.Id}");

            foreach (var values in new[] { row.EffectValue1, row.EffectValue2, row.EffectValue3, row.EffectValue4, row.EffectValue5 })
            {
                var output = ParseOutput(row.Id, values);
                intervals.Add(output.IntervalSeconds);

                if (!data.Items.Exists(output.ItemId) || output.IntervalSeconds == 0
                                                      || output.Cost > 0 && !data.Items.IsMoneyType(output.MoneyType))
                    throw new ResourceException("P_HouseGlobalEffectTable.json", $"invalid timed output {row.Id}");
            }
        }

        // Settlement batches complete cycles in chronological order. Native effects share one period.
        if (intervals.Count != 1)
            throw new ResourceException("P_HouseGlobalEffectTable.json", "timed outputs must share a settlement period");

        foreach (var level in _levels.Values) ValidateRewards(level.Id, UpgradeRewards(level.IntelLevel), data.Items);
    }

    public PHouseDispatchTable? Get(uint id) => _dispatch.GetValueOrDefault(id);
    public PHouseFragment? Fragment(uint id) => _fragments.GetValueOrDefault(id);
    public PHouseFragment? FragmentForHouse(uint house) => _fragmentsByHouse.GetValueOrDefault(house);
    public PIntelLevel? IntelLevel(uint level) => _levels.GetValueOrDefault(level);
    public uint IntelClaimCooldown => _constants[IntelConstant.CollectInterval];
    public uint IntelPoolCapacity => _constants[IntelConstant.PoolCapacity];
    public uint IntelIncomeIntervalMinutes => _constants[IntelConstant.IncomeInterval];
    public uint RiskRecoverSeconds => _constants[IntelConstant.RiskRecoverTime];
    public uint RiskCapacity => _constants[IntelConstant.RiskCapacity];
    public uint InitialRisk => _constants[IntelConstant.InitialRisk];
    public uint RiskLimit => _constants[IntelConstant.RiskLimit];

    public IReadOnlyList<ItemGrant> DispatchRewards(uint house) => ParseRewards(_dispatch[house].DispatchItem);
    public IReadOnlyList<ItemGrant> UpgradeRewards(uint level) => ParseRewards(_levels[level].Reward);

    public HouseFragmentDrop? RollFragment(uint house, Random random)
    {
        if (!_fragmentDrops.TryGetValue(house, out var drops)) return null;

        var roll = random.NextInt64(drops.Sum(drop => (long)drop.Weight));
        foreach (var drop in drops)
        {
            if (roll < drop.Weight) return drop.FragmentId == 0 ? null : drop;
            roll -= drop.Weight;
        }

        throw new InvalidOperationException($"Fragment roll exhausted the dispatch pool for building {house}.");
    }

    private HouseFragmentDrop ParseFragmentDrop(uint house, string value)
    {
        var parts = value.Split('=');
        if (parts.Length != 3 || !uint.TryParse(parts[0], out var id) || !uint.TryParse(parts[1], out var count)
            || !uint.TryParse(parts[2], out var weight) || weight == 0
            || id != 0 && (!_fragments.ContainsKey(id) || count == 0))
            throw new ResourceException("P_HouseDispatchTable.json", $"Invalid fragment drop '{value}' for building {house}.");

        return new(id, count, weight);
    }

    public IReadOnlyList<PHouseDispatchEffectTable> CharacterEffects(uint house, uint character, uint level)
    {
        var skills = _characters.GetValueOrDefault(character)?.FirstOrDefault(row => row.Level <= level)?.SkillIdList ?? [];
        return skills.Where(id => _effects[id].Condition.Contains(house)).Select(id => _effects[id]).ToArray();
    }

    public IReadOnlyList<HouseTimedOutput> TimedOutputs(PHouseTable house, uint character, uint level)
    {
        if (house.HouseType != HouseType.Intel) return [];

        return (_global.GetValueOrDefault(character) ?? []).Where(row => row.Condition.Contains(house.IntelBuildType.ToString()))
            .Select(row => ParseOutput(row.Id, level >= 80 ? row.EffectValue5
                : level >= 60 ? row.EffectValue4
                : level >= 40 ? row.EffectValue3
                : level >= 20 ? row.EffectValue2 : row.EffectValue1)).ToArray();
    }

    private static HouseTimedOutput ParseOutput(uint id, IReadOnlyList<string> values)
    {
        if (values.Count != 5) throw new ResourceException("P_HouseGlobalEffectTable.json", $"effect {id} needs five output parameters");

        return new(id, uint.Parse(values[0]), uint.Parse(values[1]), int.Parse(values[2]), uint.Parse(values[3]), uint.Parse(values[4]));
    }

    private static IReadOnlyList<ItemGrant> ParseRewards(IEnumerable<string> values) => values.Where(value => value != "0").Select(value => {
        var parts = value.Split('=');

        if (parts.Length != 2 || !uint.TryParse(parts[0], out var id) || !uint.TryParse(parts[1], out var count) || count == 0)
            throw new ResourceException("housing rewards", $"invalid reward {value}");

        return new ItemGrant(id, count);
    }).ToArray();

    private static void ValidateRewards(uint id, IEnumerable<ItemGrant> rewards, ItemAssets items)
    {
        if (rewards.Any(reward => !items.Exists(reward.ItemId)))
            throw new ResourceException("housing rewards", $"row {id} references missing items");
    }
}
