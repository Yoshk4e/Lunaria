using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Gacha;

public sealed partial class GachaManager(GachaAssets assets) : TrackedObject
{
    private readonly TrackedSortedDictionary<uint, GachaPoolState> __tracked_pools = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, GachaPoolState> _pools { get; }
    private readonly TrackedSortedDictionary<GachaFamily, GachaPityState> __tracked_pity = [];
    [Tracked]
    private partial TrackedSortedDictionary<GachaFamily, GachaPityState> _pity { get; }
    private readonly TrackedSortedDictionary<uint, uint> __tracked_copies = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, uint> _copies { get; }
    private bool __trackedHasSingleDraw;
    [Tracked]
    public partial bool HasSingleDraw { get; private set; }
    private bool __trackedHasMultiDraw;
    [Tracked]
    public partial bool HasMultiDraw { get; private set; }

    public GachaSave Save => new(_pools.Values.ToArray(), _pity.Values.ToArray(), HasSingleDraw, HasMultiDraw,
        _copies.ToDictionary(pair => pair.Key, pair => pair.Value));

    public void Load(GachaSave? saved)
    {
        _pools.Clear();
        _pity.Clear();
        _copies.Clear();

        foreach (var state in saved?.Pools ?? [])
            if (assets.Get(state.PoolId) is not null)
                _pools[state.PoolId] = state;

        foreach (var state in saved?.Pity ?? [])
            if (Enum.IsDefined(state.Family))
                _pity[state.Family] = state;

        foreach (var pair in saved?.CharacterCopies ?? new Dictionary<uint, uint>())
            _copies[pair.Key] = pair.Value;
        HasSingleDraw = saved?.HasSingleDraw ?? false;
        HasMultiDraw = saved?.HasMultiDraw ?? false;
        AcceptLoadedState();
    }

    public GachaPoolState State(uint id) => _pools.GetValueOrDefault(id) ?? new(id, 0, 0, false, 0, 0);
    public GachaPityState Pity(GachaFamily family) => _pity.GetValueOrDefault(family) ?? new(family);
    private static uint Remaining(uint limit, uint progress) => limit == 0 ? 0 : limit - Math.Min(limit, progress);

    private static uint DailyCount(GachaPoolState state, DateTimeOffset now) =>
        GameDay.Start(now).ToUnixTimeSeconds() > state.DayAnchor ? 0 : state.DailyCount;

    public int CheckDraw(uint id, bool multi, DateTimeOffset now)
    {
        if (assets.Get(id) is not {} banner) return (int)EnmTextCode.EnmTextGachaDropErr;
        if (!banner.Open(now)) return (int)EnmTextCode.EnmTextGachaTimeErr;

        var state = State(id);
        var count = multi ? GachaAssets.MultiDrawCount : 1;
        var total = state.Total + (ulong)count;
        if (banner.Family == GachaFamily.Beginner && !multi) return (int)EnmTextCode.EnmTextWrongParam;

        if (total > uint.MaxValue || banner.Rules.MaxDrawCount != 0 && total > banner.Rules.MaxDrawCount)
            return (int)EnmTextCode.EnmTextGachaNewbieClosed;

        if (banner.Rules.DailyDrawLimit != 0 && DailyCount(state, now) + (ulong)count > banner.Rules.DailyDrawLimit)
            return (int)EnmTextCode.EnmTextGachaDailyLimit;

        return 0;
    }

    public GachaPoolInfo PoolInfo(uint id, DateTimeOffset now, bool locked = false)
    {
        if (assets.Get(id) is not {} banner) return new GachaPoolInfo { PoolId = id, Ret = (uint)EnmTextCode.EnmTextGachaDropErr };

        var state = State(id);
        var pity = Pity(banner.Family);
        var rules = banner.Rules;

        return new GachaPoolInfo {
            // The client lists a pool only while this is 0 (open) or 1 (locked).
            Ret = rules.MaxDrawCount != 0 && state.Total >= rules.MaxDrawCount ? (uint)EnmTextCode.EnmTextGachaNewbieClosed :
                locked ? 1u : banner.Open(now) ? 0u : (uint)EnmTextCode.EnmTextGachaTimeErr,
            PoolId = id, ActivityId = banner.Row.JumpActivityId, CurrencyId = { rules.CurrencyIds },
            SingleCost = rules.SingleCost, MultCost = rules.MultiCost,
            StartTime = banner.Availability.Start is {} start ? checked((ulong)start.ToUnixTimeSeconds()) : 0,
            EndTime = banner.Availability.End is {} end ? checked((ulong)end.ToUnixTimeSeconds()) : 0,
            DailyDrawLimit = rules.DailyDrawLimit,
            SsrTriggerLeftDraw = Remaining(rules.FiveStarPity, pity.SinceFive),
            SsrupTriggerLeftDraw = Remaining(rules.FeaturedFiveStarPity, pity.SinceFeaturedFive),
            MaxDrawCount = rules.MaxDrawCount, TakeRebateMaxDraws = state.ClaimedRebateThrough,
            TakeSelfSelectDraws = rules.SelfSelectDraws, IsTakeSelfSelectReward = state.SelfSelectClaimed,
            SelfSelectItemList = { rules.SelfSelectDraws == 0 ? [] : banner.FiveStarItems }, AccumulateDrawCount = state.Total
        };
    }

    public uint RecordCharacterCopy(uint character, uint knownCopies)
    {
        var copies = checked(Math.Max(_copies.GetValueOrDefault(character), knownCopies) + 1);
        _copies[character] = copies;
        return copies;
    }
}
