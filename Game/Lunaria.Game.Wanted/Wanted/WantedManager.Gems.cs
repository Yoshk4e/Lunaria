using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Wanted;

public sealed partial class WantedManager
{
    private readonly TrackedSet<uint> __trackedObtainedGems = [];
    [Tracked]
    public partial TrackedSet<uint> ObtainedGems { get; }
    [Untracked]
    private readonly Queue<WantedGemChange> _gemResults = new();

    public bool GemAutoEquipOff => _run?.Gems.AutoEquipOff ?? false;
    public IReadOnlyList<WantedGem> Gems => _run?.Gems.Inventory.OrderBy(pair => pair.Key)
        .Select(pair => new WantedGem { GemId = pair.Key, Level = pair.Value }).ToArray() ?? [];

    public IReadOnlyList<EventRequirement> TakeGemKindProgress()
    {
        if (_run is not { } run) return [];

        // Transformations only consume max-level gems, whose IDs remain in Maxed for the rest of the run.
        var kinds = (uint)run.Gems.Inventory.Keys.Union(run.Gems.Maxed).Count();
        var credited = run.Gems.CreditedKindCount;
        if (kinds <= credited) return [];

        var reached = assets.Unlocks.WantedGemKindRules.Where(rule => rule.KindCount > credited && rule.KindCount <= kinds).ToArray();
        if (reached.Length > 0) run.Gems = run.Gems with { CreditedKindCount = reached.Max(rule => rule.KindCount) };
        return reached.Select(rule => rule.Event).ToArray();
    }

    public IReadOnlyList<WantedGemChange> DrainGemResults()
    {
        var result = _gemResults.ToArray();
        _gemResults.Clear();
        return result;
    }

    public int SetGemAutoEquip(uint wantedId, bool off)
    {
        if (_run is not {} run || run.EntryId != wantedId)
            return (int)EnmTextCode.EnmTextWantedNotInWanted;

        run.Gems = run.Gems with { AutoEquipOff = off };
        return 0;
    }

    private bool GemUnlocked(PWPGem gem) => AwardUnlocked(gem.LockType, gem.LockParam);

    private bool GemAvailable(RunState run, PWPGem gem) => GemUnlocked(gem)
                                                           && gem.TeamLimitType.Allows(gem.TeamLimitParam, run.Gems.Characters)
                                                           && (!run.Gems.Inventory.TryGetValue(gem.Id, out var level) ||
                                                               level < gem.GemLevelMax)
                                                           && (gem.RecycleToPool != 0 || !run.Gems.Maxed.Contains(gem.Id));

    private IEnumerable<uint> GemCandidates(RunState run) => assets.WantedGems.Pool(assets.Wanted.Entry(run.EntryId)!.WpGemGroup)
        .Select(row => assets.WantedGems.Get(row.GemId)!)
        .Where(gem => gem.ModeType == WantedGemForm.Base && GemAvailable(run, gem)).Select(gem => gem.Id);

    private WantedGemOffer PreviewGem(RunState run, uint id)
    {
        var gem = assets.WantedGems.Get(id)!;
        var owned = run.Gems.Inventory.GetValueOrDefault(id);
        var level = Math.Min(gem.GemLevelMax, owned == 0 ? gem.GemLevelDefault : owned + 1);
        var policy = assets.Policy.Wanted.Gems;

        var boosted = owned > 0 && level < gem.GemLevelMax && !run.Gems.BoostUsed
                      && _random.Next(RateScale) <
                      Math.Clamp((long)policy.BoostChancePercent * 100 + Modifier(WantedAttribute.GemBonusRateAdd), 0, RateScale);
        var bonus = boosted ? (uint)Math.Min(gem.GemLevelMax, (ulong)owned + policy.BoostLevels) : level;
        if (boosted) run.Gems = run.Gems with { BoostUsed = true };
        return new(id, level, boosted, bonus);
    }

    private void ObtainGem(RunState run, WantedGemOffer result, bool transformation = false)
    {
        var gem = assets.WantedGems.Get(result.Id)!;
        var inventory = run.Gems.Inventory.ToDictionary();
        inventory[result.Id] = result.FinalLevel;
        var maxed = run.Gems.Maxed.ToHashSet();
        if (result.FinalLevel == gem.GemLevelMax) maxed.Add(result.Id);
        run.Gems = run.Gems with { Inventory = inventory, Maxed = maxed.Order().ToArray() };
        _gemResults.Enqueue(new(result, transformation));
    }

    private int ApplyGemChoice(RunState run, WantedStepAward award, uint gemId)
    {
        if (award.Gems.FirstOrDefault(gem => gem.Id == gemId) is not {} offered)
            return (int)EnmTextCode.EnmTextWantedStepWrongAward;

        if (run.Gems.Inventory.GetValueOrDefault(gemId) >= offered.FinalLevel)
            return (int)EnmTextCode.EnmTextWantedStepWrongAward;

        ObtainGem(run, offered);
        return 0;
    }

    private IEnumerable<PWPGem> AvailableRecipes(WantedGemForm form)
    {
        if (_run is not {} run || !run.Current.EventDone || run.Current.Awards.Any(award => !award.Chosen)
            || run.Step < assets.Policy.Wanted.Gems.ReshapeFromStep
            || run.Gems.Transformations >= assets.Policy.Wanted.Gems.TransformationsPerRoom)
            return [];

        var pool = assets.WantedGems.Pool(assets.Wanted.Entry(run.EntryId)!.WpGemGroup).Select(row => row.GemId).ToHashSet();

        return assets.WantedGems.Recipes.Where(recipe => recipe.ModeType == form && GemAvailable(run, recipe)
                                                                                 && (form == WantedGemForm.Reformed ||
                                                                                     pool.Contains(recipe.Id))
                                                                                 && recipe.GemSource.All(source =>
                                                                                     run.Gems.Inventory.TryGetValue(source, out var level)
                                                                                     && level == assets.WantedGems.Get(source)!.GemLevelMax))
            .OrderBy(recipe => recipe.Id);
    }

    public IReadOnlyList<WantedGemEvolve> GemEvolutions() => AvailableRecipes(WantedGemForm.Reshaped)
        .Take((int)assets.Wanted.GemEvolutionListLength)
        .Select(row => new WantedGemEvolve { SrcGemId = row.GemSource.Single(), TargetGemId = row.Id }).ToArray();

    public IReadOnlyList<WantedGemMerge> GemMerges() => AvailableRecipes(WantedGemForm.Reformed)
        .Take((int)assets.Wanted.GemMergeListLength)
        .Select(row => new WantedGemMerge { TargetGemId = row.Id, MaterialGemIds = { row.GemSource.Order() } }).ToArray();

    public SCWantedGemEvolveRsp EvolveGem(WantedGemEvolve? request)
    {
        if (request is null || !GemEvolutions().Any(offer => offer.Equals(request)))
            return new SCWantedGemEvolveRsp { Result = (int)EnmTextCode.EnmTextWrongParam };

        var result = TransformGem(request.TargetGemId);
        return new SCWantedGemEvolveRsp { SrcGemId = request.SrcGemId, TargetGemInfo = result.ToProto(), IsFinish = !HasGemTransformations };
    }

    public SCWantedGemMergeRsp MergeGem(WantedGemMerge? request)
    {
        if (request is null || !GemMerges().Any(offer => offer.TargetGemId == request.TargetGemId
                                                         && offer.MaterialGemIds.Order().SequenceEqual(request.MaterialGemIds.Order())))
            return new SCWantedGemMergeRsp { Result = (int)EnmTextCode.EnmTextWrongParam };

        var result = TransformGem(request.TargetGemId);
        return new SCWantedGemMergeRsp { MergeInfo = request.Clone(), TargetGemInfo = result.ToProto(), IsFinish = !HasGemTransformations };
    }

    public bool HasGemTransformations => GemEvolutions().Count > 0 || GemMerges().Count > 0;

    private WantedGemOffer TransformGem(uint target)
    {
        var run = _run!;
        var recipe = assets.WantedGems.Get(target)!;
        var inventory = run.Gems.Inventory.ToDictionary();
        foreach (var material in recipe.GemSource) inventory.Remove(material);
        run.Gems = run.Gems with { Inventory = inventory, Transformations = run.Gems.Transformations + 1 };
        var result = PreviewGem(run, target);
        ObtainGem(run, result, transformation: true);
        return result;
    }
}
