using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Dungeons;

public sealed partial class DungeonManager
{
    private readonly TrackedSortedDictionary<ulong, DungeonPendingReward> __tracked_pending = [];
    [Tracked]
    private partial TrackedSortedDictionary<ulong, DungeonPendingReward> _pending { get; }
    public IReadOnlyCollection<DungeonPendingReward> PendingRewards => _pending.Values.ToArray();

    public void LoadPendingRewards(IEnumerable<DungeonPendingReward> rewards, DateTimeOffset now)
    {
        _pending.Clear();

        foreach (var reward in rewards)
        {
            if (CheckSelection(reward.DungeonId, reward.SelectDropId, reward.ContinuousTimes, now, checkAttempts: false) != 0)
                throw new InvalidDataException($"Invalid saved dungeon reward {reward.DungeonId}.");

            if (_pending.Values.Any(previous => assets.Dungeons.Dungeon(previous.DungeonId)!.DungeonGroupId
                                                == assets.Dungeons.Dungeon(reward.DungeonId)!.DungeonGroupId))
                throw new InvalidDataException("Duplicate pending reward in a dungeon group.");

            if (reward.ExpiresAt > now) _pending.Add(reward.DungeonId, reward);
        }
    }

    private void ExpireRewards(DateTimeOffset now)
    {
        foreach (var id in _pending.Values.Where(reward => reward.ExpiresAt <= now).Select(reward => reward.DungeonId).ToArray())
            _pending.Remove(id);
    }

    public uint RemainingClaims(ulong id, DateTimeOffset now)
    {
        var type = assets.Dungeons.TypeInstance(assets.Dungeons.Dungeon(id)!.DungeonTypeId)!;
        var (day, week) = RemainingAttempts(type.Id, now);
        return type.LimitType switch { DungeonLimit.Day => day, DungeonLimit.Week => week, _ => 0 };
    }

    public int CheckClaim(ulong id, EnmRewardGetMethod method, DateTimeOffset now)
    {
        ExpireRewards(now);
        if (!Enum.IsDefined(method)) return (int)EnmTextCode.EnmTextWrongParam;

        if (method == EnmRewardGetMethod.EnmRewardGetGiveup)
            return assets.Dungeons.Dungeon(id) is null ? (int)EnmTextCode.EnmTextDungeonsFail : 0;
        if (!_pending.TryGetValue(id, out var reward)) return (int)EnmTextCode.EnmTextDungeonsSelectRewardNone;

        var dungeon = assets.Dungeons.Dungeon(id)!;
        var instance = assets.Dungeons.TypeInstance(dungeon.DungeonTypeId)!;
        if (!CanConsumeAttempt(dungeon, reward.ContinuousTimes, now)) return (int)EnmTextCode.EnmTextDungeonsCountMax;

        if (method == EnmRewardGetMethod.EnmRewardGetMulti
            && (instance.MultiReward < 2 || !IsConditionMet(instance.MultiRewardCondition)))
            return (int)EnmTextCode.EnmTextDungeonsMultiRewardConditionNotMet;

        return 0;
    }

    private uint ClaimMultiplier(ulong id, EnmRewardGetMethod method) => method == EnmRewardGetMethod.EnmRewardGetMulti ?
        assets.Dungeons.TypeInstance(assets.Dungeons.Dungeon(id)!.DungeonTypeId)!.MultiReward :
        1;

    public ulong ClaimCost(ulong id, EnmRewardGetMethod method) => method == EnmRewardGetMethod.EnmRewardGetGiveup ?
        0 :
        (ulong)assets.Dungeons.TypeInstance(assets.Dungeons.Dungeon(id)!.DungeonTypeId)!.VitalityCost
        * _pending[id].ContinuousTimes * ClaimMultiplier(id, method);

    public (IReadOnlyList<ItemGrant> Base, IReadOnlyList<ItemGrant> Extra) Claim(
        ulong id,
        EnmRewardGetMethod method,
        Random random,
        DateTimeOffset now
    )
    {
        var check = CheckClaim(id, method, now);
        if (check != 0) throw new InvalidOperationException($"Dungeon claim rejected: {check}.");

        if (method == EnmRewardGetMethod.EnmRewardGetGiveup)
        {
            _pending.Remove(id);
            return ([], []);
        }
        var reward = _pending[id];
        _pending.Remove(id);
        var basic = new List<ItemGrant>();
        var extra = new List<ItemGrant>();
        var multiplier = ClaimMultiplier(id, method);

        for (uint batch = 0; batch < multiplier; batch++)
        for (uint count = 0; count < reward.ContinuousTimes; count++)
            (batch == 0 ? basic : extra).AddRange(assets.DungeonRewards.Roll(reward.SelectDropId, random));
        ConsumeAttempt(assets.Dungeons.Dungeon(id)!.DungeonTypeId, reward.ContinuousTimes, now);
        return (basic, extra);
    }
}
