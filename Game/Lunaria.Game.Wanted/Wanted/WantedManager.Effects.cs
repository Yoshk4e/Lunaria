using System.Globalization;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private const int RateScale = 10_000;
    private const uint SeedVentureEffect = 12004;
    [Untracked]
    private ulong _offeredAward;

    public IReadOnlyList<uint> ActiveEffectIds => _run is not {} run ?
        [] :
        run.Effects.Nodes
            .SelectMany(id => assets.WantedProgress.Node(id)!.NodeEffects)
            .Concat(run.Relics.SelectMany(id => assets.Wanted.Relic(id)!.RelicEffect))
            .Concat(run.Blesses.SelectMany(id => assets.Wanted.Bless(id)!.Effect)).Distinct().Order().ToArray();

    public IEnumerable<AttributeModifier> OutsideModifiers => ActiveEffectIds.Select(assets.Wanted.Effect)
        .Where(effect => effect.EffectType == WantedEffectType.AddOutsideBuff)
        .SelectMany(effect => effect.EffectParam.Split('#').Select(uint.Parse)).SelectMany(assets.WantedModifiers.Of);

    private int Modifier(WantedAttribute attribute) => ActiveEffectIds.Select(assets.Wanted.Effect)
        .Where(effect => effect.EffectType == WantedEffectType.ModAttr)
        .Select(effect => effect.EffectParam.Split('='))
        .Where(parts => parts.Length == 2 && uint.Parse(parts[0], CultureInfo.InvariantCulture) == (uint)attribute)
        .Sum(parts => int.Parse(parts[1], CultureInfo.InvariantCulture));

    public bool MatchesPoster(uint id) => _run is {} run && assets.Wanted.Entry(run.EntryId)!.WantedPosterId == id;

    public void OnBattleStarted()
    {
        if (_run is null) return;

        TriggerEffects(WantedEffectTrigger.BattleStart, ActiveEffectIds);
        FlushEffectAwards();
    }

    private void AcquireRelic(RunState run, uint id)
    {
        run.Relics.Add(id);
        var effects = assets.Wanted.Relic(id)!.RelicEffect;
        var anchors = run.Effects.SpendAnchors.ToDictionary();
        foreach (var effect in effects) anchors[effect] = run.Effects.Spent;
        run.Effects = run.Effects with { SpendAnchors = anchors };
        TriggerEffects(WantedEffectTrigger.Acquire, effects);
    }

    private void TriggerEffects(WantedEffectTrigger trigger, IEnumerable<uint> ids, uint defeatedEnemies = 0)
    {
        if (_run is not {} run) return;

        foreach (var id in ids.ToArray())
        {
            var effect = assets.Wanted.Effect(id);
            var timing = id == SeedVentureEffect ? WantedEffectTrigger.BattleStart : effect.Trigger;

            if (timing != trigger ||
                effect.EffectType is WantedEffectType.ModAttr or WantedEffectType.AddBattleEffect or WantedEffectType.AddOutsideBuff)
                continue;

            var count = run.Effects.Executions.GetValueOrDefault(id);
            if (effect.ExcuteCount > 0 && count >= effect.ExcuteCount) continue;

            var times = TriggerCount(run, effect);

            for (ulong index = 0; index < times && (effect.ExcuteCount == 0 || count < effect.ExcuteCount); index++)
            {
                // Probability is absent for guaranteed native effects, including all current Mementos.
                if (effect.Probability > 0 && _random.Next(RateScale) >= effect.Probability) continue;

                ExecuteEffect(run, effect, defeatedEnemies);
                count++;
            }
            var executions = run.Effects.Executions.ToDictionary();
            executions[id] = count;
            run.Effects = run.Effects with { Executions = executions };
        }
    }

    private static ulong TriggerCount(RunState run, PWantedPosterEffect effect)
    {
        if (effect.ConditionType == 0) return 1;

        if (effect.ConditionType != 2 || effect.Trigger != WantedEffectTrigger.Spend
                                      || !ulong.TryParse(effect.ConditionParam, out var threshold) || threshold == 0)
            throw new ResourceException("P_WantedPosterEffect.json", $"Unsupported condition on effect {effect.Id}.");

        var anchor = run.Effects.SpendAnchors.GetValueOrDefault(effect.Id);
        var times = (run.Effects.Spent - anchor) / threshold;
        var anchors = run.Effects.SpendAnchors.ToDictionary();
        anchors[effect.Id] = anchor + times * threshold;
        run.Effects = run.Effects with { SpendAnchors = anchors };
        return times;
    }

    private void ExecuteEffect(RunState run, PWantedPosterEffect effect, uint defeatedEnemies)
    {
        switch (effect.EffectType)
        {
            case WantedEffectType.AddAward:
                var choices = BuildAwards(run, [], effect.EffectParam.Split('#').Select(uint.Parse));
                run.Effects = run.Effects with { PendingAwards = run.Effects.PendingAwards.Concat(choices).ToArray() };
                break;
            case WantedEffectType.AddCoin:
                CreditCoins(uint.Parse(effect.EffectParam, CultureInfo.InvariantCulture));
                break;
            case WantedEffectType.AddCoinPerEnemy:
                CreditCoins(checked(defeatedEnemies * uint.Parse(effect.EffectParam, CultureInfo.InvariantCulture)));
                break;
            case WantedEffectType.AddCoinBaseCurrent:
                CreditCoins(
                    checked((uint)((ulong)run.CoinsCurrent * uint.Parse(effect.EffectParam, CultureInfo.InvariantCulture) / RateScale)));
                break;
            case WantedEffectType.AddCoinBaseRelic:
                var values = effect.EffectParam.Split('#').Select(uint.Parse).ToArray();
                CreditCoins(checked(values[0] + values[1] * ((uint)run.Relics.Count - 1)));
                break;
            default:
                throw new ResourceException("P_WantedPosterEffect.json", $"Unsupported server effect {effect.Id}: {effect.EffectType}.");
        }
    }

    private void FlushEffectAwards()
    {
        if (_run is not {} run || run.Effects.PendingAwards.Count == 0) return;

        var choices = run.Effects.PendingAwards;
        run.Current = run.Current with { Awards = run.Current.Awards.Concat(choices).ToArray() };
        run.Effects = run.Effects with { PendingAwards = [] };
    }

    /// <summary>
    /// The choice the player has to make now. Only one is offered at a time: when a message lists several awards of the
    /// same type, the client shows a single one and the others can no longer be chosen.
    /// </summary>
    public CmdWantedStepAward? AwardOffer()
    {
        if (_run is not {} run || !run.Current.EventDone) return null;

        var award = run.Current.Awards.FirstOrDefault(row => !row.Chosen);
        _offeredAward = award?.Uid ?? 0;
        return award is null ? null : ToAwardData(award);
    }

    /// <summary>The current choice when the client has not received it yet.</summary>
    public CmdWantedStepAward? TakeAwardOffer()
    {
        var offered = _offeredAward;
        return AwardOffer() is {} award && award.Uid != offered ? award : null;
    }

    private void ApplyEventInterest(RunState run)
    {
        var rate = Modifier(WantedAttribute.CurrentCoinFinishEvent);

        if (rate > 0) CreditCoins(checked((uint)((long)run.CoinsCurrent * rate / RateScale)));
        else if (rate < 0) run.CoinsCurrent -= (uint)Math.Min(run.CoinsCurrent, -(long)run.CoinsCurrent * rate / RateScale);
    }
}
