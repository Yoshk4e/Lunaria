using System.Text.Json;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class GachaAssets
{
    public const int RateScale = 10000;
    public const int MultiDrawCount = 10;
    private readonly Dictionary<uint, GachaBanner> _banners;
    private readonly Dictionary<uint, GachaRebate[]> _rebates;
    private readonly ItemAssets _items;

    public GachaAssets(
        IReadOnlyDictionary<string, CGachaTable> pools,
        IReadOnlyDictionary<string, CGachaRebateTable> rebates,
        ItemAssets items,
        string bannerFile
    )
    {
        _items = items;

        var file = JsonSerializer.Deserialize<BannerFile>(File.ReadAllBytes(bannerFile), ResourceJson.Options)
                   ?? throw new ResourceException("banners.json", "missing banner configuration");
        Bonuses = file.Bonuses;
        Tutorial = file.Tutorial;

        _banners = file.Banners.ToDictionary(availability => availability.PoolId, availability => {
            var row = pools.Values.SingleOrDefault(row => row.Id == availability.PoolId)
                      ?? throw new ResourceException("banners.json", $"unknown native pool {availability.PoolId}");

            if (!file.Rules.TryGetValue(row.GachaTypeShare, out var rules))
                throw new ResourceException("banners.json", $"missing rules for {row.GachaTypeShare}");

            return new GachaBanner(row, rules, availability);
        });

        _rebates = rebates.Values.GroupBy(row => row.GroupId).ToDictionary(group => group.Key,
            group => group.OrderBy(row => row.CountTrigger).Select(Rebate).ToArray());
        foreach (var banner in _banners.Values) Validate(banner);

        if (_banners.Count == 0 || !items.Exists(Bonuses.MindShardItem) || !items.Exists(Bonuses.MindGrainItem)
            || !_banners.ContainsKey(Tutorial.PoolId) || !items.Exists(Tutorial.ItemId) || Tutorial.Level == 0)
            throw new ResourceException("banners.json", "invalid bonuses or tutorial configuration");

        if (Tutorial.StepId == 0 || Tutorial.Level != Starter.CharacterLevel
                                 || !_banners[Tutorial.PoolId].FourStarItems.Contains(Tutorial.ItemId)
                                 || Bonuses.FiveStar == 0 || Bonuses.FourStar == 0 || Bonuses.ThreeStar == 0
                                 || Bonuses.DuplicateTraitLimit == 0 || Bonuses.ExcessFiveStar == 0 || Bonuses.ExcessFourStar == 0)
            throw new ResourceException("banners.json", "invalid tutorial reward or duplicate conversion");
    }

    public GachaBonuses Bonuses { get; }
    public GachaTutorial Tutorial { get; }
    public int Count => _banners.Count;
    public IReadOnlyList<GachaBanner> Banners => _banners.Values.OrderBy(banner => banner.Id).ToArray();
    public GachaBanner? Get(uint id) => _banners.GetValueOrDefault(id);

    public IReadOnlyList<GachaRebate> Rebates(uint id) =>
        Get(id) is {} banner ? _rebates.GetValueOrDefault(banner.Row.RebateGroupId) ?? [] : [];

    public uint CharacterOf(uint itemId) =>
        _items.Get(itemId) is { UseType: (int)ItemUseType.AddCharacter, Param.Count: > 0 } row ? row.Param[0] : 0;

    public Rarity RarityOf(uint itemId) => (Rarity)(_items.Get(itemId)?.Rare ?? 0);

    public bool Featured(GachaBanner banner, uint itemId, Rarity rarity)
    {
        var characters = rarity == Rarity.FiveStar ? banner.Row.SsrCharacters : banner.Row.SrCharacters;
        var motives = rarity == Rarity.FiveStar ? banner.Row.SsrMotives : banner.Row.SrMotives;
        return CharacterOf(itemId) is not 0 and var character ? characters.Contains(character) : motives.Contains(itemId);
    }

    private GachaRebate Rebate(CGachaRebateTable row)
    {
        if (row.CountTrigger == 0 || row.TriggerRewardItemid.Count != row.TriggerRewardItemCount.Count
                                  || row.TriggerRewardItemid.Count == 0)
            throw new ResourceException("C_GachaRebateTable.json", $"invalid rewards at {row.Id}");

        var items = row.TriggerRewardItemid.Zip(row.TriggerRewardItemCount, (id, count) => new ItemGrant(id, count)).ToArray();

        if (items.Any(item => !_items.Exists(item.ItemId) || item.Count == 0))
            throw new ResourceException("C_GachaRebateTable.json", $"unknown or empty reward at {row.Id}");

        return new GachaRebate(row.CountTrigger, items);
    }

    private void Validate(GachaBanner banner)
    {
        var rules = banner.Rules;

        if (banner.Limited ? rules.FeaturedFiveStarPity == 0 || rules.FiveStarPity != 0
                : rules.FeaturedFiveStarPity != 0 || rules.FiveStarPity == 0)
            throw new ResourceException("banners.json", $"pool {banner.Id} needs one guarantee, for the featured five-star on limited banners only");

        if (rules.SoftPity is {} curve && (curve.StartDraw == 0 || curve.StartDraw >= rules.Guarantee
                                                                || curve.PeakRate <= rules.GuaranteedFiveStarBaseRate
                                                                || curve.PeakRate + (ulong)rules.OtherFiveStarRate + rules.FourStarRate > RateScale
                                                                || !(curve.Exponent > 0)))
            throw new ResourceException("banners.json", $"invalid soft-pity curve for pool {banner.Id}");

        if (!Enum.IsDefined(banner.Family) || rules.SingleCost == 0 || rules.MultiCost == 0 || rules.CurrencyIds.Count == 0
            || rules.CurrencyIds.Distinct().Count() != rules.CurrencyIds.Count || rules.CurrencyIds.Any(id => !_items.Exists(id))
            || rules.FiveStarRate + (ulong)rules.FourStarRate > RateScale || rules.FeaturedShare > RateScale
            || rules.FourStarPity == 0
            || banner.Availability.Start is {} start && banner.Availability.End <= start)
            throw new ResourceException("banners.json", $"invalid rules for pool {banner.Id}");

        foreach (var (rarity, pool) in new[] {
                     (Rarity.FiveStar, banner.FiveStarItems), (Rarity.FourStar, banner.FourStarItems),
                     (Rarity.ThreeStar, banner.ThreeStarItems)
                 })
        {
            if (pool.Count == 0 || pool.Distinct().Count() != pool.Count || pool.Any(id => RarityOf(id) != rarity))
                throw new ResourceException("C_GachaTable.json", $"invalid {rarity}-star items in pool {banner.Id}");

            if (banner.Limited && rarity >= Rarity.FourStar &&
                (!pool.Any(id => Featured(banner, id, rarity)) || pool.All(id => Featured(banner, id, rarity))))
                throw new ResourceException("C_GachaTable.json", $"missing featured or standard {rarity}-star items in pool {banner.Id}");
        }

        if (banner.Row.RebateGroupId != 0 && !_rebates.ContainsKey(banner.Row.RebateGroupId))
            throw new ResourceException("C_GachaTable.json", $"missing rebate group for pool {banner.Id}");

        var currencies = rules.CurrencyIds.Select(_items.MoneyTypeOf).Where(type => type is not null).ToArray();

        if (currencies.Distinct().Count() != currencies.Length)
            throw new ResourceException("banners.json", $"pool {banner.Id} repeats the same wallet currency");
    }

    private sealed record BannerFile(
        Dictionary<GachaFamily, GachaRules> Rules,
        List<GachaAvailability> Banners,
        GachaBonuses Bonuses,
        GachaTutorial Tutorial
    );
}
