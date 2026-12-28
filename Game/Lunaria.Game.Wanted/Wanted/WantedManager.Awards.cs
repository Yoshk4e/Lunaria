using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager : TrackedObject
{
    private IReadOnlyList<WantedStepAward> BuildAwards(RunState run, List<ItemGrant> grants, IEnumerable<uint>? definitions = null)
    {
        var currentEvent = assets.Wanted.Event(run.Current.EventId)!;
        var choices = new List<WantedStepAward>();

        foreach (var definitionId in definitions ?? currentEvent.EventFinishAward)
        {
            var definition = assets.Wanted.Award(definitionId)!;
            if (_random.Next(100) >= definition.Probability) continue;

            var rule = definition.Rule;
            var type = definition.Behavior;

            if (type is EWantedAwardType.AddCoinTypeA or EWantedAwardType.AddCoinTypeB)
            {
                var currency = rule.Currency == WantedCurrencySource.Run ?
                    assets.Wanted.Poster(assets.Wanted.Entry(run.EntryId)!.WantedPosterId)!.CurrencyId :
                    rule.CurrencyItemId;

                if (rule.Amount == 0 || !assets.Items.Exists(currency))
                    throw new ResourceException("S_WantedPosterAwardTable.json", $"Award {definitionId} has invalid currency parameters.");

                if (currency == CurrencyId)
                {
                    var battle = definitions is null && IsBattleType(currentEvent.WantedEventType);
                    var rate = battle ? Math.Max(0, RateScale + Modifier(WantedAttribute.CoinRate)) : RateScale;
                    CreditCoins(checked((uint)((ulong)rule.Amount * (uint)rate / RateScale)));
                } else grants.Add(new ItemGrant(currency, rule.Amount));
                continue;
            }

            var candidates = Candidates(type, rule, run);

            if (type is EWantedAwardType.AddGemSelect or EWantedAwardType.AddGemRandom)
                candidates.RemoveAll(id => choices.Any(choice => choice.Gems.Any(gem => gem.Id == id)));

            var select = type is EWantedAwardType.AddBlessSelect or EWantedAwardType.AddRelicSelect or EWantedAwardType.AddCreatureSelect
                or EWantedAwardType.AddGemSelect;
            var count = select ? assets.Policy.Wanted.SelectOptions : _random.Next(rule.MinCount, rule.MaxCount + 1);
            var drawn = Draw(candidates, count, definition, run);
            if (drawn.Count == 0) continue;

            if (select)
            {
                Offer(definitionId, type, drawn);
                continue;
            }

            foreach (var id in drawn)
            {
                switch (type)
                {
                    case EWantedAwardType.AddBlessRandom: run.Blesses.Add(id); break;
                    case EWantedAwardType.AddRelicRandom: AcquireRelic(run, id); break;
                    case EWantedAwardType.AddGemRandom: ObtainGem(run, PreviewGem(run, id)); break;
                    case EWantedAwardType.AddOneCreature:
                        if (run.Bionics.Count >= assets.Wanted.CreatureMaxCount) Offer(definitionId, EWantedAwardType.AddCreatureSelect, [id]);
                        else AddBionics(id);
                        break;
                    default: throw new InvalidOperationException($"Unsupported Wanted award behavior {type}");
                }
            }
        }
        return choices;

        void Offer(uint definitionId, EWantedAwardType type, IReadOnlyList<uint> options) => choices.Add(new WantedStepAward(
            definitionId, ids.Next(), (uint)type, options, false) {
            Gems = type == EWantedAwardType.AddGemSelect ? options.Select(id => PreviewGem(run, id)).ToArray() : []
        });
    }

    private List<uint> Candidates(EWantedAwardType type, WantedAwardRule rule, RunState run)
    {
        IEnumerable<uint> ids = type switch {
            EWantedAwardType.AddGemSelect or EWantedAwardType.AddGemRandom => GemCandidates(run),
            EWantedAwardType.AddBlessSelect or EWantedAwardType.AddBlessRandom => assets.Wanted.AllBlesses
                .Where(b => BlessAvailable(run, b) && Quality(b.BlessType)).Select(b => b.Id),
            EWantedAwardType.AddRelicSelect or EWantedAwardType.AddRelicRandom => assets.Wanted.AllRelics
                .Where(r => AwardUnlocked(r.LockType, r.LockParam) && Quality(r.Quality) && !run.Relics.Contains(r.Id)).Select(r => r.Id),
            EWantedAwardType.AddCreatureSelect or EWantedAwardType.AddOneCreature => assets.Wanted.AllCreatures
                .Where(c => IsConditionMet(c.UnlockCondition) && Quality(c.Quality)).Select(c => c.Id),
            _ => throw new InvalidOperationException($"Unsupported Wanted award behavior {type}")
        };

        return ids.Where(id => (rule.Candidates.Length == 0 || rule.Candidates.Contains(id)) && !rule.Excluded.Contains(id)).Distinct()
            .ToList();

        bool Quality(uint quality) => rule.Qualities.Length == 0 || rule.Qualities.Contains(quality);
    }

    private bool BlessAvailable(RunState run, PWantedPosterBlessTable bless) => AwardUnlocked(bless.LockType, bless.LockParam)
        && !assets.Policy.Wanted.UnreleasedBlesses.Contains(bless.Id)
        && bless.TeamLimitType.Allows(bless.TeamLimitParam, run.Gems.Characters) && !run.Blesses.Contains(bless.Id);

    private List<uint> Draw(List<uint> pool, int count, SWantedPosterAwardTable definition, RunState run)
    {
        var drawn = new List<uint>();
        var weights = new Dictionary<uint, long>();
        var creatures = definition.Behavior is EWantedAwardType.AddCreatureSelect or EWantedAwardType.AddOneCreature;

        if (creatures)
            foreach (var owned in run.Bionics)
            foreach (var modifier in assets.Wanted.Creature(owned.EntryId)!.CreatureWeightAmend)
            {
                var parts = modifier.Split('=');

                if (parts.Length == 2 && uint.TryParse(parts[0], out var id) && uint.TryParse(parts[1], out var boost))
                    weights[id] = checked(weights.GetValueOrDefault(id) + boost);
            }

        while (pool.Count > 0 && drawn.Count < count)
        {
            var total = pool.Sum(Weight);
            var roll = _random.NextInt64(total);
            var index = 0;
            while (index < pool.Count - 1 && (roll -= Weight(pool[index])) >= 0) index++;
            drawn.Add(pool[index]);
            pool.RemoveAt(index);
        }
        return drawn;

        long Weight(uint id) => (long)definition.Rule.Weights.GetValueOrDefault(id, assets.Policy.Wanted.DefaultCandidateWeight)
                                + weights.GetValueOrDefault(id);
    }

    private uint RedemptionStep => _run is not {} run ? 0 : run.Current.EventDone ? run.Step : run.Step - 1;

    public bool CanRedeem => _run is {} run && (!assets.Policy.Wanted.RedeemOncePerCompletedStep
                                                || RedemptionStep > 0 && !run.RedeemedSteps.Contains(RedemptionStep));

    public void MarkRedeemed()
    {
        if (!CanRedeem) throw new InvalidOperationException("Wanted redemption is not eligible");

        _run!.RedeemedSteps.Add(RedemptionStep);
    }
}
