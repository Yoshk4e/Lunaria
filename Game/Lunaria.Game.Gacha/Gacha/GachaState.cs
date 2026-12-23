using Lunaria.Game.Resources;

namespace Lunaria.Game.Gacha;

public sealed record GachaPoolState(
    uint PoolId,
    uint Total,
    uint ClaimedRebateThrough,
    bool SelfSelectClaimed,
    uint DailyCount,
    long DayAnchor
);

public sealed record GachaPityState(
    GachaFamily Family,
    uint SinceFive = 0,
    uint SinceFeaturedFive = 0,
    uint SinceFour = 0,
    uint SinceFeaturedFour = 0
);

public sealed record GachaSave(
    IReadOnlyList<GachaPoolState> Pools,
    IReadOnlyList<GachaPityState> Pity,
    bool HasSingleDraw,
    bool HasMultiDraw,
    IReadOnlyDictionary<uint, uint> CharacterCopies
);

public sealed record GachaClaim(int Result, IReadOnlyList<ItemGrant> Items);
public sealed record PullOutcome(uint ItemId, Rarity Rarity, bool IsFeatured);
