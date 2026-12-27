using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed record WantedShopGroup(uint Id, uint Count);

public sealed class WantedShopAssets
{
    private readonly Dictionary<uint, PWPShop> _goods;
    private readonly Dictionary<uint, PWPShop[]> _groups;
    private readonly Dictionary<uint, WantedShopGroup[]> _shops;
    public IReadOnlyList<PWPSwitch> Switches { get; }

    public WantedShopAssets(IEnumerable<PWPShop> goods, WantedAssets wanted, WantedGemAssets gems, IEnumerable<PWPSwitch> switches)
    {
        Switches = switches.OrderBy(row => row.Id).ToArray();
        if (Switches.Count > (int)EnmSizeLimit.MaxWantedSwitchLen || Switches.Select(row => row.Id).Distinct().Count() != Switches.Count
            || Switches.Select(row => row.ShopType).Distinct().Count() != Switches.Count
            || Switches.Any(row => row.Id == 0 || !Enum.IsDefined(row.ShopType) || !Enum.IsDefined(row.DefaultValue)))
            throw new ResourceException("P_WPSwitch.json", "Invalid Wanted shop description switches.");

        _goods = goods.ToDictionary(row => row.Id);
        _groups = _goods.Values.GroupBy(row => row.Group).ToDictionary(group => group.Key, group => group.OrderBy(row => row.Id).ToArray());

        foreach (var row in _goods.Values)
        {
            var exists = row.ShopType switch {
                WantedShopResource.Bless => wanted.Bless(row.ResourceId) is not null,
                WantedShopResource.Relic => wanted.Relic(row.ResourceId) is not null,
                WantedShopResource.Creature => wanted.Creature(row.ResourceId) is not null,
                WantedShopResource.Gem => gems.Get(row.ResourceId) is not null,
                _ => false
            };

            if (!exists || row.CostNum == 0)
                throw new ResourceException("P_WPShop.json", $"Invalid Wanted product {row.Id}.");
        }
        _shops = wanted.AllShops.ToDictionary(shop => shop.Id, shop => shop.Param.Select(ParseGroup).ToArray());

        foreach (var (shop, groups) in _shops)
            if (groups.Any(group => !_groups.TryGetValue(group.Id, out var candidates) || candidates.Length < group.Count)
                || groups.Select(group => group.Id).Distinct().Count() != groups.Length)
                throw new ResourceException("P_WantedPosterShop.json", $"Invalid product groups in Wanted shop {shop}.");
    }

    public PWPShop? Good(uint id) => _goods.GetValueOrDefault(id);
    public IReadOnlyList<PWPShop> Group(uint id) => _groups.GetValueOrDefault(id) ?? [];
    public IReadOnlyList<WantedShopGroup> Groups(uint shop) => _shops.GetValueOrDefault(shop) ?? [];

    private static WantedShopGroup ParseGroup(string value)
    {
        var parts = value.Split('=');

        if (parts.Length != 2 || !uint.TryParse(parts[0], out var id) || !uint.TryParse(parts[1], out var count) || count == 0)
            throw new ResourceException("P_WantedPosterShop.json", $"Invalid shop group {value}.");

        return new(id, count);
    }
}
