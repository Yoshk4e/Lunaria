using Msg;
using Lunaria.Game.Resources;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public AchievementData AchievementData()
    {
        using var operationTime = BeginOperation();
        RefreshAchievements();
        return Achievements.ToAchievementData();
    }

    private void RefreshAchievements()
    {
        foreach (var rule in Wanted.TakeGemKindProgress())
            GlobalEvents.Record(rule.SubType, rule.Args, 1);

        foreach (var completed in Achievements.Reconcile(
                     (type, args) => GlobalEvents.Progress(type, args, CurrentGlobalProgress), UtcNow))
            _changes.Add(completed);
    }

    private ulong CurrentAchievementProgress(GlobalEventSub type, IReadOnlyList<string> args, ulong first)
    {
        return type switch {
            GlobalEventSub.UnlockSubRegionTeleportPoint => (ulong)UnlockAssets.NumericArgs(args).Count(Map.IsTeleportUnlocked),
            GlobalEventSub.CollectSubRegionBox => RegionalChestProgress(args),
            GlobalEventSub.CharacterGemEquipCount when first > 0 => CharactersWithCatalystTypes(first),
            GlobalEventSub.WantedTalentTreeProgress when first is > 0 and <= uint.MaxValue => (ulong)Wanted.ActiveTalentCount((uint)first),
            GlobalEventSub.CharacterFollowMinute => Affinities.Save.Characters.Select(character => character.Visits.CompanionSeconds)
                .DefaultIfEmpty().Max(),
            GlobalEventSub.FirstCharacterBreakLevelUp => Characters.All.Select(character => (ulong)character.BreakLevel).DefaultIfEmpty().Max(),
            GlobalEventSub.FirstTalentLevelUp => Characters.All.SelectMany(character => Skills.TalentsOf(character.InstId).Nodes.Values)
                .Select(node => (ulong)node.Level).DefaultIfEmpty().Max(),
            GlobalEventSub.FirstMotiveLevelUp => Motives.All.Select(motive => (ulong)motive.Level).DefaultIfEmpty().Max(),
            GlobalEventSub.FirstMotiveBreakLevelUp => Motives.All.Where(motive => first == 0 || (ulong)assets.Motives.Type(motive.MotiveId) == first)
                .Select(motive => (ulong)motive.BreakLevel).DefaultIfEmpty().Max(),
            GlobalEventSub.TalentCount => (ulong)Characters.All.Count(character =>
                Skills.TalentsOf(character.InstId).Nodes.Values.Aggregate(0UL, (total, node) => total + node.Level) >= first),
            GlobalEventSub.ActiveConstellationCount => Skills.Constellations.Where(pair => first == 0 || Characters.Get(pair.Key)?.CharacterId == first)
                .Aggregate(0UL, (count, pair) => count + pair.Value),
            GlobalEventSub.AddCharacterRare => CharacterCount(args, first),
            GlobalEventSub.MainEquipMaxRefineCount => (ulong)Equipment.All.Count(entry => assets.Equipment.IsMain(entry.Tid)
                && (first == 0 || assets.Equipment.Level(entry.Tid) == first)
                && entry.Refinements.Count > 0 && entry.Refinements.All(level => level >= assets.Equipment.RefineMax(entry.Tid))),
            GlobalEventSub.AllSubEquipLevelCharCount => CharactersWithSubEquipment(first),
            _ => 0
        };
    }

    private ulong RegionalChestProgress(IReadOnlyList<string> args)
    {
        if (args is not [var templates, var subRegions])
            return 0;

        var templateIds = UnlockAssets.NumericArgs([templates]).ToHashSet();
        var subRegionIds = UnlockAssets.NumericArgs([subRegions]).ToHashSet();

        return (ulong)Collections.CollectedInstances.Count(id =>
            assets.Collections.WorldObject(id) is { } placement
            && templateIds.Contains(placement.TemplateId)
            && subRegionIds.Contains(placement.BlockId));
    }

    private ulong CharactersWithCatalystTypes(ulong required)
    {
        var members = Teams.All.SelectMany(team => team.Members)
            .Concat(TemporarySelections.Where(team => team.Type != EnmTmpTeamType.Wanted).SelectMany(team => team.Members));

        return (ulong)members.Where(member =>
                (ulong)member.Gems.Select(assets.Gems.TypeOf).Where(type => type != 0).Distinct().Count() >= required)
            .Select(member => member.CharacterId).Distinct().Count();
    }

    private ulong CharacterCount(IReadOnlyList<string> args, ulong rarity)
    {
        var excluded = UnlockAssets.NumericArgs(args.Skip(1));
        return (ulong)Characters.All.Count(character => !excluded.Contains(character.CharacterId)
            && (rarity == 0 || assets.Characters.Get(character.CharacterId)?.Rarity == rarity));
    }

    private ulong CharactersWithSubEquipment(ulong level)
    {
        var slots = assets.Equipment.SubSlots;
        return (ulong)Characters.All.Count(character => slots.All(slot => Equipment.All.Any(entry => entry.OwnerUid == character.InstId
            && !assets.Equipment.IsMain(entry.Tid) && assets.Equipment.Slot(entry.Tid) == slot && assets.Equipment.Level(entry.Tid) >= level)));
    }
}
