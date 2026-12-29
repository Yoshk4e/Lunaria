using Lunaria.Common.Tracking;
using Lunaria.Common;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private WantedStepState BuildStep(PWantedPosterEntryTable entry, uint route, uint step)
    {
        var processes = assets.Wanted.StepsOf(route, step);
        var process = processes.Count == 0 ? null : processes[_random.Next(processes.Count)];
        var processId = process?.Id ?? 0;
        var eventId = PickEvent(process);

        return new WantedStepState(
            step,
            EnmWantedStepStatus.EnmWssStart,
            processId,
            eventId,
            EventDone: false,
            []);
    }

    /// <summary>Event pools use inferred server rules because the recovered tables omit membership.</summary>
    private uint PickEvent(PWantedPosterProcessTable? process)
    {
        if (process is null)
            return 0;

        var pool = process.Pool[_random.Next(process.Pool.Count)];
        return assets.WantedEventPools.Choose(pool, _random);
    }

    private (bool, SCWantedStepNtf?, IReadOnlyList<ItemGrant>) CompleteEvent(
        RunState run, uint defeatedEnemies = 0, IReadOnlyList<WantedBattleAwardRow>? tiers = null)
    {
        Log.Event("wanted event {EventId} completed at step {Step} of {MaxStep}", run.Current.EventId, run.Step, run.MaxStep);
        var drop = new List<ItemGrant>();
        ApplyEventInterest(run);

        var currentEvent = assets.Wanted.Event(run.Current.EventId)!;
        var isBattle = IsBattleType(currentEvent.WantedEventType);

        if (isBattle)
            TriggerEffects(WantedEffectTrigger.BattleWin, ActiveEffectIds, defeatedEnemies);

        var awardIds = tiers is null
            ? currentEvent.EventFinishAward
            : currentEvent.EventFinishAward.Concat(tiers.SelectMany(tier => tier.Award));
        var awards = BuildAwards(run, drop, awardIds.Concat(run.Rewards.AdventureAwards), applyBattleCoinRate: isBattle);
        if (run.Rewards.AdventureAwards.Count > 0) run.Rewards = run.Rewards with { AdventureAwards = [] };
        var localCurrency = drop.Where(grant => grant.ItemId == CurrencyId).Sum(grant => (long)grant.Count);
        if (localCurrency > 0) CreditCoins(checked((uint)localCurrency));
        drop.RemoveAll(grant => grant.ItemId == CurrencyId);

        run.Current = run.Current with {
            EventDone = true,
            Status = EnmWantedStepStatus.EnmWssFinished,
            // Effects may have granted awards before the event ended.
            Awards = [..run.Current.Awards, ..awards]
        };
        FlushEffectAwards();

        if (run.Step < run.MaxStep)
        {
            var process = assets.Wanted.StepsOf(run.RouteId, run.Step + 1).Single();

            foreach (var poolId in process.Pool)
            {
                var doors = run.NextEvents.Select(id => assets.Wanted.Event(id)!.DoorNpcId).ToHashSet();

                var excluded = assets.WantedEventPools.Entries(poolId)
                    .Where(candidate => doors.Contains(assets.Wanted.Event(candidate.EventId)!.DoorNpcId))
                    .Select(candidate => candidate.EventId).ToArray();

                if (excluded.Length == assets.WantedEventPools.Entries(poolId).Count)
                {
                    Log.Stage("wanted pool {PoolId} shares doors already offered at step {Step}", poolId, run.Step + 1);
                    continue;
                }
                run.NextEvents.Add(assets.WantedEventPools.Choose(poolId, _random, excluded));
            }
        }

        return (true, ToStepNotification(), drop);
    }

    /// <summary>
    /// Each row already holds the total for a run that ends on that step, so only the last finished one is paid.
    /// </summary>
    public IReadOnlyList<ItemGrant> SettlementRewards()
    {
        if (_run is not { } run) return [];

        var row = assets.Wanted.StepCount(run.EntryId, FinishedStep(run));
        return row is null ? [] : row.Award.Select(ParseStepGrant).ToArray();
    }

    private static uint FinishedStep(RunState run) => run.Current.EventDone ? run.Step : run.Step - 1;

    private int ApplyAward(RunState run, uint type, uint award, ulong replacedBionicsUniqId)
    {
        switch (type)
        {
            case (uint)EWantedAwardType.AddBlessSelect:
                if (assets.Wanted.Bless(award) is null)
                    return (int)EnmTextCode.EnmTextWantedStepWrongAward;

                run.Blesses.Add(award);
                return 0;

            case (uint)EWantedAwardType.AddRelicSelect:
                if (assets.Wanted.Relic(award) is null)
                    return (int)EnmTextCode.EnmTextWantedStepWrongAward;

                AcquireRelic(run, award);
                return 0;

            case (uint)EWantedAwardType.AddCreatureSelect:
                if (assets.Wanted.Creature(award) is null)
                    return (int)EnmTextCode.EnmTextWantedStepWrongAward;

                return AddBionics(award, replacedBionicsUniqId);

            default:
                return (int)EnmTextCode.EnmTextWantedStepWrongAward;
        }
    }

    private int AddBionics(uint entryId, ulong replacedUniqId = 0)
    {
        var run = _run!;
        var nextId = ids.Next();

        if (run.Bionics.Count >= assets.Wanted.CreatureMaxCount)
        {
            var replaced = run.Bionics.FirstOrDefault(b => b.UniqId == replacedUniqId);

            if (replaced is null)
                return (int)EnmTextCode.EnmTextWantedBionicsReplaceIdNotExist;

            run.Bionics.Remove(replaced);
        }

        run.Bionics.Add(new WantedBionics(entryId, nextId));
        return 0;
    }

    private IReadOnlyList<ItemGrant> AdvanceStep(RunState run, uint eventId)
    {
        var entry = assets.Wanted.Entry(run.EntryId)!;
        var next = run.Step + 1;
        run.History.Add(run.Current.EventId);
        run.Current = BuildStep(entry, run.RouteId, next) with { EventId = eventId };
        run.ClearedAdventureBattlefield = 0;
        run.UnlimitedNum = assets.Wanted.StepsOf(run.RouteId, next).Single().StepType == (uint)WantedStepType.Bonus ? 1U : 0U;
        run.Gems = run.Gems with { BoostUsed = false, Transformations = 0 };
        run.NextEvents.Clear();
        run.Shops.Clear();

        if (assets.Wanted.Npc(run.Current.EventId) is { NpcType: (uint)WantedNpcType.Adventure } npc)
            run.Adventures.RemoveAll(a => a.AdventureId == npc.Params);
        run.Step = next;
        return assets.Wanted.Event(eventId)!.WantedEventType == (uint)WantedEventType.Shop ? CompleteEvent(run).Item3 : [];
    }

    private PWantedPosterEntryTable? PreviousDifficultyEntry(PWantedPosterEntryTable entry) =>
        assets.Wanted.EntriesOf(entry.WantedPosterId)
            .FirstOrDefault(other => other.Difficulty == entry.Difficulty - 1);

    private static bool IsBattleType(uint wantedEventType) =>
        wantedEventType is (uint)WantedEventType.Battle
            or (uint)WantedEventType.Elite
            or (uint)WantedEventType.Boss
            or (uint)WantedEventType.Battle2
            or (uint)WantedEventType.EndlessBattle;
}
