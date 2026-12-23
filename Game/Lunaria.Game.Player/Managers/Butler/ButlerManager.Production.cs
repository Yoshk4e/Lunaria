using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed partial class ButlerManager
{
    public static bool Periodic(ButlerSkillEffect type) =>
        type is ButlerSkillEffect.GainItem or ButlerSkillEffect.ButlerAffinity or ButlerSkillEffect.ButlerExp;

    public IReadOnlyList<uint> Settle(DateTimeOffset now, Func<uint, bool> owned, Random random)
    {
        var changed = new HashSet<uint>();
        var timers = _production.Timers.ToDictionary(row => (row.House, row.Group));
        var time = now.ToUnixTimeSeconds();

        foreach (var house in assets.Houses.Where(id => owned(id) && Active(id)))
        foreach (var group in assets.Groups)
        {
            var level = Math.Min(Level(group, owned), assets.HouseCap(house, group));
            if (assets.Skill(group, level) is not {} row || !Periodic(row.SkillEffectType)) continue;

            var rule = ButlerAssets.Periodic(row);
            var interval = rule.IntervalSeconds;
            var limit = rule.StorageSeconds;

            if (!timers.TryGetValue((house, group), out var timer))
            {
                timers[(house, group)] = new(house, group, time, time, [], []);
                changed.Add(house);
                continue;
            }
            var cycles = Math.Min(Math.Max(0, (time - timer.LastTick) / interval), Math.Max(0, (limit - timer.ProducedSeconds) / interval));
            if (cycles == 0) continue;

            var items = timer.Items;
            var experience = timer.Experience;

            if (row.SkillEffectType == ButlerSkillEffect.GainItem)
                items = MergeItems(items.Concat(assets.PeriodicItems(row, (ulong)cycles, random)));
            else
            {
                var uid = Residents(house).Housekeeper;
                var amount = checked((ulong)cycles * rule.Amount);

                experience = experience.Where(value => value.Character != uid)
                    .Append(new(uid, checked(experience.FirstOrDefault(value => value.Character == uid)?.Amount + amount ?? amount)))
                    .ToArray();
            }

            timers[(house, group)] = timer with {
                LastTick = checked(timer.LastTick + cycles * interval),
                ProducedSeconds = checked(timer.ProducedSeconds + cycles * interval),
                Items = items,
                Experience = experience
            };
            changed.Add(house);
        }

        if (changed.Count != 0)
            _production = _production with { Timers = timers.Values.OrderBy(row => row.House).ThenBy(row => row.Group).ToArray() };
        return changed.Order().ToArray();
    }

    private static IReadOnlyList<ItemGrant> MergeItems(IEnumerable<ItemGrant> items) => items.GroupBy(item => item.ItemId)
        .Select(group => new ItemGrant(group.Key, checked((uint)group.Sum(item => (long)item.Count)))).OrderBy(item => item.ItemId).ToArray();

    public IReadOnlyList<ButlerPendingInfo> Pending(uint house, Func<uint, bool> owned)
    {
        var result = new List<ButlerPendingInfo>();

        foreach (var timer in _production.Timers.Where(timer => timer.House == house))
        {
            var level = Math.Min(Level(timer.Group, owned), assets.HouseCap(house, timer.Group));
            if (assets.Skill(timer.Group, level) is not {} row) continue;

            var rule = ButlerAssets.Periodic(row);
            var end = checked(timer.Started + rule.StorageSeconds);
            var next = checked(timer.LastTick + rule.IntervalSeconds);
            if (timer.ProducedSeconds + rule.IntervalSeconds > rule.StorageSeconds || !Active(house)) next = 0;
            var info = new ButlerPendingInfo { SkillGroup = timer.Group, Level = level };
            var exp = timer.Experience.Aggregate(0UL, (sum, value) => checked(sum + value.Amount));

            switch (row.SkillEffectType)
            {
                case ButlerSkillEffect.GainItem:
                    info.GainItems = new ButlerPendingItems {
                        Items = { timer.Items.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }) },
                        StoreEndTime = end, NextGainTime = next
                    };
                    break;
                case ButlerSkillEffect.ButlerAffinity:
                    info.AffinityExp = new ButlerPendingAffinityExp { Exp = exp, StoreEndTime = end, NextGainTime = next };
                    break;
                case ButlerSkillEffect.ButlerExp:
                    info.CharExp = new ButlerPendingCharExp { Exp = exp, StoreEndTime = end, NextGainTime = next };
                    break;
            }
            result.Add(info);
        }
        return result.OrderBy(row => row.SkillGroup).ToArray();
    }

    public IReadOnlyList<ButlerTimer> Claimable(uint house, uint group = 0) => _production.Timers
        .Where(timer => timer.House == house && (group == 0 || timer.Group == group)
                                             && (timer.Items.Count != 0 || timer.Experience.Any(value => value.Amount != 0)))
        .OrderBy(timer => timer.Group).ToArray();

    public void Claimed(IReadOnlyList<ButlerTimer> claimed, DateTimeOffset now)
    {
        var keys = claimed.Select(row => (row.House, row.Group)).ToHashSet();
        var time = now.ToUnixTimeSeconds();

        _production = _production with {
            Timers = _production.Timers.Select(timer =>
                keys.Contains((timer.House, timer.Group)) ?
                    timer with { Started = time, LastTick = time, ProducedSeconds = 0, Items = [], Experience = [] } :
                    timer).ToArray()
        };
    }

    public void PauseHouse(uint house, DateTimeOffset now)
    {
        var time = now.ToUnixTimeSeconds();

        _production = _production with {
            Timers = _production.Timers.Select(timer =>
                timer.House == house ? timer with { Started = time - timer.ProducedSeconds, LastTick = time } : timer).ToArray()
        };
    }
}
