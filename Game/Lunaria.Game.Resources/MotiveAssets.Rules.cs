using System.Globalization;
using Msg;

namespace Lunaria.Game.Resources;

public sealed partial class MotiveAssets
{
    private Dictionary<string, uint> _constants = [];
    private Dictionary<uint, uint> _skins = [];
    private Dictionary<uint, IReadOnlyList<ItemGrant>> _decomposition = [];
    private Dictionary<uint, uint> _itemIds = [];
    public IReadOnlyList<uint> ExpItemIds { get; private set; } = [];
    public uint MaxDecomposeCount { get; private set; }
    public uint MinLevel => _constants["LevelMin"];
    public uint MinRefine => _constants["RefineMin"];
    public uint MinBreak => _constants["BreakLevelMin"];
    public uint AutoLockRare => _constants["AutoLockRare"];
    public uint MaxCostCount => _constants["CostCountMax"];
    public int LevelCurrency => checked((int)_constants["LevelUpCurrencyID"]);
    public int BreakCurrency => checked((int)_constants["BreakUpCurrencyID"]);

    private void InitializeRules(GameData data)
    {
        _constants = data.PMotiveConstConfig.Values.ToDictionary(row => row.Key,
            row => uint.Parse(row.Value, CultureInfo.InvariantCulture));
        ExpItemIds = Enumerable.Range(1, 4).Select(index => _constants[$"LevelUpItemID{index}"]).ToArray();
        _skins = data.PMotiveSkinTable.Values.ToDictionary(row => row.Id, row => row.MotiveId);
        _decomposition = data.PDecomposeMotiveTable.Values.ToDictionary(row => row.Id,
            row => (IReadOnlyList<ItemGrant>)row.Items.Select(ParseGrant).ToArray());
        MaxDecomposeCount = (uint)decimal.Parse(data.PDecomposeConstTable.Values
            .Single(row => row.Key == "MaxDecomposeCount").Value, CultureInfo.InvariantCulture);
        _itemIds = data.PItemTable.Values.Where(row => row.UseType == (int)ItemUseType.AddMotive && row.Param.Count > 0)
            .GroupBy(row => row.Param[0]).ToDictionary(group => group.Key, group => group.Min(row => row.Id));
    }

    public uint ItemId(uint id) => _itemIds.TryGetValue(id, out var item) ? item
        : throw new ResourceException("P_ItemTable.json", $"Motive {id} has no grant item");
    public bool SkinExists(uint id) => _skins.ContainsKey(id);
    public int CheckSkin(uint id, uint stage, uint skin, IReadOnlyCollection<uint> unlocked)
    {
        if (skin == 0)
            return 0;
        if (!_skins.TryGetValue(skin, out var owner) || owner != id)
            return (int)EnmTextCode.EnmTextMotiveSkinNotMatch;
        if (Row(id).BreakSkinId == skin)
            return stage >= _constants["SkinRewardBreakLevel"] ? 0 : (int)EnmTextCode.EnmTextMotiveSkinBreakNotEnough;
        return unlocked.Contains(skin) ? 0 : (int)EnmTextCode.EnmTextMotiveSkinNotUnlock;
    }
    public IReadOnlyList<ItemGrant>? DecomposeRewards(uint id) => _decomposition.GetValueOrDefault(Rarity(id));

    public uint RecycleExp(uint id, uint level)
    {
        var baseExp = Rarity(id) switch {
            5 => _constants["SSRExp"],
            4 => _constants["SRExp"],
            3 => _constants["RExp"],
            _ => throw new ResourceException("P_MotiveTable.json", $"unsupported recycle rarity for Motive {id}")
        };
        var invested = Enumerable.Range((int)MinLevel, checked((int)(level - MinLevel)))
            .Sum(at => (long)Cost(id, (uint)at).MaxExp);
        return checked(baseExp + (uint)(invested * _constants["ExpRecycleRate"] / BasisPoints));
    }

    public long LevelUpMoney(uint id, uint level, uint currentExp, uint addedExp, uint cap)
    {
        var pool = (ulong)currentExp + addedExp;
        long money = 0;
        while (level < cap && pool >= Cost(id, level).MaxExp)
        {
            var cost = Cost(id, level);
            if (cost.MaxExp == 0)
                throw new ResourceException("P_MotiveLevelCostTable.json", $"zero EXP cost for Motive {id}, level {level}");
            pool -= cost.MaxExp;
            money += cost.Money;
            level++;
        }
        return money;
    }

    private static ItemGrant ParseGrant(string entry)
    {
        var pair = entry.Split('=');
        if (pair.Length != 2 || !uint.TryParse(pair[0], out var id) || !uint.TryParse(pair[1], out var count))
            throw new ResourceException("P_DecomposeMotiveTable.json", $"invalid reward {entry}");
        return new(id, count);
    }
}
