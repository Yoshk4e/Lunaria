using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class HouseShopAssets
{
    private readonly Dictionary<uint, PHouseShopGoodsTable> _goods;
    private readonly Dictionary<uint, PHouseShopGoodsTable[]> _pools;
    private readonly Dictionary<uint, PHouseShopMemberLevelTable> _levels;
    private readonly uint[] _paidRefreshPrices;

    internal HouseShopAssets(GameData data, uint maxLevel, uint freeRefreshes, uint experiencePercent)
    {
        MaxLevel = maxLevel;
        FreeRefreshes = freeRefreshes;
        ExperiencePercent = experiencePercent;
        _goods = data.PHouseShopGoodsTable.Values.ToDictionary(row => row.Id);
        _levels = data.PHouseShopMemberLevelTable.Values.ToDictionary(row => row.Id);
        _pools = _goods.Values.GroupBy(row => row.MemberLevel)
            .ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).ToArray());

        var refreshes = data.PHouseShopRefreshTable.Values.OrderBy(row => row.Id).ToArray();
        if (refreshes.Length == 0 || refreshes.Where((row, index) => row.Id != index + 1 || row.RefreshCost == 0).Any())
            throw new ResourceException("P_HouseShopRefreshTable.json", "invalid paid refresh schedule");
        _paidRefreshPrices = refreshes.Select(row => row.RefreshCost).ToArray();

        if (_levels.Count != MaxLevel)
            throw new ResourceException("P_HouseShopMemberLevelTable.json", "membership levels do not match the house shop level cap");
        if (_goods.Values.Select(row => row.Version).Distinct().Count() != 1 ||
            _goods.Values.Any(row => !_levels.ContainsKey(row.MemberLevel) || !data.Items.Exists(row.ItemId)
                || row.Price == 0 || row.ItemCount == 0 || row.Weight == 0))
            throw new ResourceException("P_HouseShopGoodsTable.json", "invalid shop goods or mixed catalog versions");

        for (uint level = 1; level <= MaxLevel; level++)
        {
            if (!_levels.TryGetValue(level, out var row) || row.Exp == 0 || row.GoodsNum == 0 ||
                row.GoodsNum > (uint)EnmSizeLimit.MaxHouseShopGoodsNum ||
                !_pools.TryGetValue(level, out var pool) ||
                pool.Select(good => good.ItemId).Distinct().Count() < row.GoodsNum)
                throw new ResourceException("P_HouseShopMemberLevelTable.json", $"invalid level or stock pool for membership {level}");
        }
    }

    public uint MaxLevel { get; }
    public uint FreeRefreshes { get; }
    public uint ExperiencePercent { get; }
    public uint MaxRefreshStep => FreeRefreshes + (uint)_paidRefreshPrices.Length;
    public PHouseShopMemberLevelTable Level(uint id) => _levels[id];
    public PHouseShopGoodsTable? Good(uint id) => _goods.GetValueOrDefault(id);

    public uint RefreshPrice(uint used) => used < FreeRefreshes
        ? 0
        : _paidRefreshPrices[Math.Min(used - FreeRefreshes, (uint)_paidRefreshPrices.Length - 1)];

    public IReadOnlyList<uint> DrawGoods(uint level, IReadOnlySet<uint> existingItems, int count, Random random)
    {
        var eligible = _pools[level].Where(row => !existingItems.Contains(row.ItemId)).ToList();
        var goods = new List<uint>(count);
        while (goods.Count < count)
        {
            var roll = random.NextInt64(eligible.Sum(row => (long)row.Weight));
            foreach (var row in eligible)
            {
                roll -= row.Weight;
                if (roll >= 0) continue;

                goods.Add(row.Id);
                eligible.RemoveAll(candidate => candidate.ItemId == row.ItemId);
                break;
            }
        }
        return goods;
    }
}
