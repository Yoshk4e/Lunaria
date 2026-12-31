using System.Collections.Frozen;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

/// <summary>For AddCoin items, Param[0] is the credited money type.</summary>
public sealed class ItemAssets
{
    public const int CharacterCardItemType = 4;
    public const int MotiveItemType = 5;

    private const int ExpItemShowType = 4;

    private readonly FrozenDictionary<int, uint> _currencyItemFor;
    private readonly FrozenDictionary<uint, int> _currencyItems;
    private readonly FrozenDictionary<uint, uint> _characterCards;
    private readonly FrozenDictionary<uint, int> _itemTypes;

    private readonly FrozenDictionary<uint, PItemTable> _items;
    private readonly FrozenSet<uint> _levelUpExpItems;
    private readonly FrozenSet<int> _moneyTypes;

    public ItemAssets(
        IReadOnlyDictionary<string, PItemTable> items,
        IReadOnlyDictionary<string, PItemTypeTable> itemTypes,
        IReadOnlyDictionary<string, PMoneyTable> money,
        IReadOnlyDictionary<string, PCharacterConstConfig> characterConst
    )
    {
        var itemMap = new Dictionary<uint, PItemTable>();

        foreach (var row in items.Values)
        {
            itemMap[row.Id] = row;
        }

        _items = itemMap.ToFrozenDictionary();

        var typeMap = new Dictionary<uint, int>();

        foreach (var row in itemTypes.Values)
        {
            typeMap[row.Id] = row.ItemType;
        }

        _itemTypes = typeMap.ToFrozenDictionary();

        var moneyTypes = new HashSet<int>();

        foreach (var row in money.Values)
        {
            moneyTypes.Add(row.MoneyType);
        }

        _moneyTypes = moneyTypes.ToFrozenSet();

        if (_items.Count == 0)
            throw new ResourceException("P_ItemTable.json", "p_itemtable has no rows");

        if (_moneyTypes.Count == 0)
            throw new ResourceException("P_MoneyTable.json", "p_moneytable has no rows");

        // Motive XP stones share Show_Type with character XP items. Use the client's item whitelist to tell them
        // apart.
        var levelUpExpItems = new HashSet<uint>();

        foreach (var row in characterConst.Values)
        {
            if (row.Key is CharacterConstant.LevelUpItemID1 or CharacterConstant.LevelUpItemID2
                or CharacterConstant.LevelUpItemID3 or CharacterConstant.LevelUpItemID4)
                levelUpExpItems.Add(row.Value);
        }

        _levelUpExpItems = levelUpExpItems.ToFrozenSet();

        var currencies = new Dictionary<uint, int>();
        var currencyFor = new Dictionary<int, uint>();

        foreach (var (itemId, row) in itemMap)
        {
            if ((ItemUseType)row.UseType != ItemUseType.AddCoin || row.Param.Count == 0)
                continue;

            var moneyType = (int)row.Param[0];

            if (_moneyTypes.Contains(moneyType))
            {
                currencies[itemId] = moneyType;

                if (!currencyFor.TryGetValue(moneyType, out var first) || itemId < first)
                    currencyFor[moneyType] = itemId;
            }
        }

        _currencyItems = currencies.ToFrozenDictionary();
        _currencyItemFor = currencyFor.ToFrozenDictionary();

        var cards = new Dictionary<uint, uint>();

        foreach (var (itemId, row) in itemMap)
        {
            if (row.CharacterId is not {} characterId)
                continue;

            if (!cards.TryGetValue(characterId, out var first) || itemId < first)
                cards[characterId] = itemId;
        }

        _characterCards = cards.ToFrozenDictionary();
    }

    public IReadOnlySet<int> MoneyTypes => _moneyTypes;

    public bool Exists(uint itemId) => _items.ContainsKey(itemId);

    public PItemTable? Get(uint itemId) => _items.GetValueOrDefault(itemId);

    public uint? CharacterOf(uint itemId) => Get(itemId)?.CharacterId;
    public uint? EquipmentOf(uint itemId) => Get(itemId)?.EquipmentId;
    public uint? MotiveOf(uint itemId) => Get(itemId)?.MotiveId;

    public int? ItemTypeOf(uint itemId) =>
        _items.TryGetValue(itemId, out var item)
        && _itemTypes.TryGetValue((uint)item.ShowType, out var itemType) ?
            itemType :
            null;

    public uint HoldLimit(uint itemId) => _items.GetValueOrDefault(itemId)?.HoldLimit ?? 0;

    public int? MoneyTypeOf(uint itemId) =>
        _currencyItems.TryGetValue(itemId, out var moneyType) ? moneyType : null;

    public PurchaseCost SplitCosts(IEnumerable<ItemGrant> costs, IReadOnlyList<(int MoneyType, long Amount)>? prices = null)
    {
        var items = new List<ItemGrant>();
        var currencies = new Dictionary<int, long>();

        foreach (var (moneyType, amount) in prices ?? [])
            currencies[moneyType] = checked(currencies.GetValueOrDefault(moneyType) + amount);

        foreach (var cost in costs)
        {
            if (MoneyTypeOf(cost.ItemId) is {} moneyType)
                currencies[moneyType] = checked(currencies.GetValueOrDefault(moneyType) + cost.Count);
            else
                items.Add(cost);
        }

        return new(items, currencies.Select(pair => (pair.Key, pair.Value)).ToArray());
    }

    public int? StaminaOf(uint itemId)
    {
        var item = _items.GetValueOrDefault(itemId);
        return item is { Param.Count: > 0 } && (ItemUseType)item.UseType == ItemUseType.AddStamina ? (int)item.Param[0] : null;
    }

    public bool IsCurrency(uint itemId) => _currencyItems.ContainsKey(itemId);

    public uint? ExpOf(uint itemId) =>
        _items.GetValueOrDefault(itemId) is { ShowType: ExpItemShowType, Param.Count: > 0 } item
        && _levelUpExpItems.Contains(itemId) ?
            item.Param[0] :
            null;

    /// <summary>
    /// Character EXP items returned for EXP spent past the level cap. The client rounds the smallest item up and returns
    /// nothing when the rest does not exceed it.
    /// </summary>
    public IReadOnlyList<ItemGrant> RecycleExp(uint exp)
    {
        var items = _levelUpExpItems
            .Select(id => (Id: id, Exp: ExpOf(id) ?? 0))
            .Where(item => item.Exp > 0)
            .OrderByDescending(item => item.Exp)
            .ToArray();

        if (items.Length == 0 || exp <= items[^1].Exp)
            return [];

        var grants = new List<ItemGrant>();

        foreach (var item in items)
        {
            var count = exp / item.Exp;
            exp %= item.Exp;

            if (item.Id == items[^1].Id && exp > 0)
                count++;

            if (count > 0)
                grants.Add(new ItemGrant(item.Id, count));
        }

        return grants;
    }

    public uint? BattlePassOf(uint itemId)
    {
        var item = _items.GetValueOrDefault(itemId);
        return item is { Param.Count: > 0 } && (ItemUseType)item.UseType == ItemUseType.AddBpExp ? item.Param[0] : null;
    }

    public uint? TeamExpOf(uint itemId)
    {
        var item = _items.GetValueOrDefault(itemId);
        return item is { Param.Count: > 0 } && (ItemUseType)item.UseType == ItemUseType.AddTeamExp ? item.Param[0] : null;
    }

    public uint? CurrencyItemFor(int moneyType) =>
        _currencyItemFor.TryGetValue(moneyType, out var itemId) ? itemId : null;

    public bool IsMoneyType(int moneyType) => _moneyTypes.Contains(moneyType);

    /// <summary>The AddCharacter item whose Param[0] is this character, for screens that show cards by item id.</summary>
    public uint? CharacterCardFor(uint characterId) =>
        _characterCards.TryGetValue(characterId, out var itemId) ? itemId : null;
}
