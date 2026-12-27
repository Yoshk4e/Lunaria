using Lunaria.Game.Resources;

namespace Lunaria.Game.Gacha;

public sealed partial class GachaManager
{
    public IReadOnlyList<PullOutcome> Pull(uint id, bool multi, DateTimeOffset now, Random random, uint? forcedItem = null)
    {
        var code = CheckDraw(id, multi, now);
        if (code != 0) throw new InvalidOperationException($"gacha pool {id} cannot draw: {code}");

        var banner = assets.Get(id)!;

        if (forcedItem is {} forced && (multi || forced != assets.Tutorial.ItemId
                                              || id != assets.Tutorial.PoolId || !banner.FourStarItems.Contains(forced)))
            throw new InvalidOperationException("invalid tutorial draw");

        var state = State(id);
        var pity = Pity(banner.Family);
        var count = multi ? GachaAssets.MultiDrawCount : 1;
        var outcomes = new List<PullOutcome>(count);

        for (var draw = 0; draw < count; draw++)
        {
            var outcome = forcedItem is {} item ? new PullOutcome(item, assets.RarityOf(item), false) : Roll(banner, pity, random);
            outcomes.Add(outcome);
            pity = Advance(pity, outcome);
        }
        _pity[banner.Family] = pity;
        var day = GameDay.Start(now).ToUnixTimeSeconds();

        _pools[id] = state with {
            Total = checked(state.Total + (uint)count),
            DailyCount = checked(DailyCount(state, now) + (uint)count),
            DayAnchor = Math.Max(state.DayAnchor, day)
        };

        if (multi) HasMultiDraw = true;
        else HasSingleDraw = true;
        return outcomes;
    }

    private PullOutcome Roll(GachaBanner banner, GachaPityState pity, Random random)
    {
        var rules = banner.Rules;
        var progress = rules.FeaturedFiveStarPity != 0 ? pity.SinceFeaturedFive : pity.SinceFive;
        var guaranteedRate = rules.GuaranteedFiveStarRateAt(progress);
        var fiveStarRate = guaranteedRate + rules.OtherFiveStarRate;
        var roll = random.Next(GachaAssets.RateScale);
        var featuredFiveDue = Due(rules.FeaturedFiveStarPity, pity.SinceFeaturedFive);
        var five = featuredFiveDue || Due(rules.FiveStarPity, pity.SinceFive) || roll < fiveStarRate;
        var featuredFourDue = Due(rules.FeaturedFourStarPity, pity.SinceFeaturedFour);

        var four = !five && (featuredFourDue || Due(rules.FourStarPity, pity.SinceFour)
                                             || roll < fiveStarRate + rules.FourStarRate);
        var rarity = five ? Rarity.FiveStar : four ? Rarity.FourStar : Rarity.ThreeStar;
        var pool = five ? banner.FiveStarItems : four ? banner.FourStarItems : banner.ThreeStarItems;

        var featured = banner.Limited && (five
            ? featuredFiveDue || roll < guaranteedRate
            : four && (featuredFourDue || random.Next(GachaAssets.RateScale) < rules.FeaturedShare));

        var eligible = banner.Limited && rarity >= Rarity.FourStar ?
            pool.Where(item => assets.Featured(banner, item, rarity) == featured).ToArray() :
            pool;
        return new PullOutcome(eligible[random.Next(eligible.Count)], rarity, featured);
    }

    private static bool Due(uint limit, uint progress) => limit != 0 && progress + 1UL >= limit;

    private static GachaPityState Advance(GachaPityState state, PullOutcome outcome) => state with {
        SinceFive = outcome.Rarity == Rarity.FiveStar ? 0 : checked(state.SinceFive + 1),
        SinceFour = outcome.Rarity >= Rarity.FourStar ? 0 : checked(state.SinceFour + 1),
        SinceFeaturedFive = outcome.Rarity == Rarity.FiveStar && outcome.IsFeatured ? 0 : checked(state.SinceFeaturedFive + 1),
        SinceFeaturedFour = outcome.Rarity == Rarity.FourStar && outcome.IsFeatured ? 0 : checked(state.SinceFeaturedFour + 1)
    };
}
