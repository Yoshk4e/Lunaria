using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources;

[JsonConverter(typeof(JsonStringEnumConverter<GachaFamily>))]
public enum GachaFamily : uint
{
    StandardCharacter = 1,
    StandardMotive = 2,
    LimitedCharacter = 3,
    LimitedMotive = 4,
    Beginner = 5
}

public sealed record GachaRules
{
    public List<uint> CurrencyIds { get; init; } = [];
    public uint SingleCost { get; init; }
    public uint MultiCost { get; init; }
    public uint FiveStarRate { get; init; }
    public uint FourStarRate { get; init; }
    public uint FeaturedShare { get; init; }
    public uint FiveStarPity { get; init; }
    public uint FeaturedFiveStarPity { get; init; }
    public uint FourStarPity { get; init; }
    public uint FeaturedFourStarPity { get; init; }
    public uint MaxDrawCount { get; init; }
    public uint DailyDrawLimit { get; init; }
    public uint SelfSelectDraws { get; init; }
    public GachaSoftPity? SoftPity { get; init; }

    /// <summary>Draws within which the guaranteed five-star arrives: the featured one on limited banners, any other elsewhere.</summary>
    public uint Guarantee => FeaturedFiveStarPity != 0 ? FeaturedFiveStarPity : FiveStarPity;

    public uint GuaranteedFiveStarBaseRate =>
        FeaturedFiveStarPity != 0 ? FiveStarRate * FeaturedShare / GachaAssets.RateScale : FiveStarRate;

    /// <summary>Rate of the five-stars outside the guarantee. Soft pity never raises it.</summary>
    public uint OtherFiveStarRate => FiveStarRate - GuaranteedFiveStarBaseRate;

    public uint GuaranteedFiveStarRateAt(uint progress)
    {
        var draw = progress + 1UL;
        if (SoftPity is not {} curve || draw < curve.StartDraw) return GuaranteedFiveStarBaseRate;

        // The peak falls on the last draw before the guarantee.
        var climb = Math.Min(1, (draw - curve.StartDraw + 1) / (double)(Guarantee - curve.StartDraw));
        var increase = (curve.PeakRate - GuaranteedFiveStarBaseRate) * Math.Pow(climb, curve.Exponent);
        return GuaranteedFiveStarBaseRate + (uint)Math.Round(increase, MidpointRounding.AwayFromZero);
    }
}

public sealed record GachaSoftPity(uint StartDraw, uint PeakRate, double Exponent);

public sealed record GachaBonuses(
    uint MindShardItem,
    uint MindGrainItem,
    uint FiveStar,
    uint FourStar,
    uint ThreeStar,
    uint DuplicateTraitLimit,
    uint ExcessFiveStar,
    uint ExcessFourStar
)
{
    public ItemGrant MotiveBonus(Rarity rarity) => rarity switch {
        Rarity.ThreeStar => new(MindGrainItem, ThreeStar),
        Rarity.FourStar => new(MindShardItem, FourStar),
        Rarity.FiveStar => new(MindShardItem, FiveStar),
        _ => throw new ArgumentOutOfRangeException(nameof(rarity))
    };

    /// <summary>Mind Shards for a duplicate of a character whose traits are all filled.</summary>
    public uint ExcessShards(Rarity rarity) => rarity switch {
        Rarity.FiveStar => ExcessFiveStar,
        Rarity.FourStar => ExcessFourStar,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity))
    };

    public IReadOnlyList<ItemGrant> CharacterRewards(Rarity rarity, uint copyNumber, uint traitItem)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(copyNumber, 1u);
        var excess = copyNumber > DuplicateTraitLimit + 1;

        var shards = rarity switch {
            _ when excess => ExcessShards(rarity),
            Rarity.FiveStar => FiveStar,
            Rarity.FourStar => FourStar,
            _ => throw new ArgumentOutOfRangeException(nameof(rarity))
        };
        var bonus = new ItemGrant(MindShardItem, shards);
        return copyNumber > 1 && !excess ? [bonus, new ItemGrant(traitItem, 1)] : [bonus];
    }
}

public sealed record GachaTutorial(uint PoolId, ulong StepId, uint ItemId, uint Level);
public sealed record GachaAvailability(uint PoolId, DateTimeOffset? Start = null, DateTimeOffset? End = null);
public sealed record GachaRebate(uint DrawCount, IReadOnlyList<ItemGrant> Items);

public sealed record GachaBanner(Tables.CGachaTable Row, GachaRules Rules, GachaAvailability Availability)
{
    public uint Id => Row.Id;
    public GachaFamily Family => Row.GachaTypeShare;
    public bool Limited => Family is GachaFamily.LimitedCharacter or GachaFamily.LimitedMotive;

    public bool Open(DateTimeOffset now) => (Availability.Start is null || now >= Availability.Start)
                                            && (Availability.End is null || now < Availability.End);

    public IReadOnlyList<uint> FiveStarItems => Row.DetailSsrItems;
    public IReadOnlyList<uint> FourStarItems => Row.DetailSrItems;
    public IReadOnlyList<uint> ThreeStarItems => Row.DetailRItems;

    public IReadOnlyList<ItemGrant>? Cost(bool multi, Func<uint, ulong> balance)
    {
        var remaining = multi ? Rules.MultiCost : Rules.SingleCost;
        var costs = new List<ItemGrant>();

        foreach (var id in Rules.CurrencyIds)
        {
            var amount = (uint)Math.Min(remaining, balance(id));
            if (amount == 0) continue;

            costs.Add(new ItemGrant(id, amount));
            remaining -= amount;
            if (remaining == 0) return costs;
        }
        return null;
    }
}
