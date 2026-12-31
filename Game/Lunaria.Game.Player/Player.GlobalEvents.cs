using System.Globalization;
using Google.Protobuf;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked]
    private SCUnlockDataGet? _lastUnlockSnapshot;

    public bool IsGlobalConditionMet(uint id) => GlobalEvents.ConditionMet(id, CurrentGlobalProgress);

    public SCUnlockDataGet UnlockData()
    {
        using var operationTime = BeginOperation();
        var data = GlobalEvents.Query(CurrentGlobalProgress);
        _lastUnlockSnapshot = data.Clone();
        return data;
    }

    public void RefreshGlobalUnlocks()
    {
        if (!HasActiveRole) return;

        RefreshAchievements();
        RefreshWindRoads();
        RefreshNewspaperMessages();
        var current = GlobalEvents.Query(CurrentGlobalProgress);

        if (_lastUnlockSnapshot is null || !current.UnlockConditionList.SequenceEqual(_lastUnlockSnapshot.UnlockConditionList))
            _changes.Add(new SCUnlockConditionUpdateNtf { UnlockConditionList = { current.UnlockConditionList } });

        if (_lastUnlockSnapshot is null || !current.UnlockFeatureList.SequenceEqual(_lastUnlockSnapshot.UnlockFeatureList))
            _changes.Add(new SCUnlockFeatureUpdateNtf { UnlockFeatureList = { current.UnlockFeatureList } });
        _lastUnlockSnapshot = current.Clone();
        UnlockConditionedHouses();

        foreach (var group in Dungeons.GroupActivations())
            _changes.Add(new SCDungeonsGroupActivateNtf { DungeonsGroupId = group });
        RefreshButlerProgress();
        RefreshInteriorTasks();
        RefreshNewbies();
        RefreshTaskActivities();
    }

    public SCUnlockFeaturePlayAnimationRsp ReadUnlockFeature(uint id)
    {
        using var operationTime = BeginOperation();
        var code = GlobalEvents.ReadFeature(id, CurrentGlobalProgress);
        if (code == 0) RefreshGlobalUnlocks();
        return new SCUnlockFeaturePlayAnimationRsp { Result = code };
    }

    public SCProgressEventTrigger TriggerGlobalEvent(uint eventType, IReadOnlyList<ByteString> args)
    {
        using var operationTime = BeginOperation();
        var type = (GlobalEventSub)eventType;
        var values = args.Select(arg => arg.ToStringUtf8()).ToArray();
        var response = new SCProgressEventTrigger { Event = eventType, Args = { args } };

        if (type is GlobalEventSub.PointRange or GlobalEventSub.EnterFlyState)
        {
            response.Result = TriggerUnlockEvent(type, values);
            return response;
        }

        if (type == GlobalEventSub.CharacterFollowMinute && assets.Unlocks.ClientCanReport(type))
        {
            response.Result = ReportCompanionTime(values);
            return response;
        }

        if (!assets.Unlocks.ClientCanReport(type) || !assets.Unlocks.HasCounter(type, values))
            response.Result = (int)EnmTextCode.EnmTextAchievementInvalidEvent;
        else
        {
            var key = UnlockAssets.Key(type, values);

            RecordProgress(assets.Unlocks.EventsOfSubType(type).Where(rule => UnlockAssets.Key(type, rule.Args) == key
                                                                              || values.Length > 0 && rule.Args.Count == 0), 1);

            // A group-stop report also establishes that the guide started, including locally saved guides.
            if (type == GlobalEventSub.GuideGroup && values.Length == 1
                                                  && uint.TryParse(values[0], out var guide) && assets.RookieGuides.Exists(guide))
                GlobalEvents.SetAtLeast(GlobalEventSub.RookieGuideStart, values, 1);
            RefreshGlobalUnlocks();
        }
        return response;
    }

    private int TriggerUnlockEvent(GlobalEventSub type, IReadOnlyList<string> args)
    {
        if (args is not [var id]
            || !uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var eventId)
            || assets.Unlocks.Event(eventId) is not PGlobalEventFinishUnlock row || row.SubType != type)
            return (int)EnmTextCode.EnmTextAchievementInvalidEvent;

        if (GlobalEvents.Value(type, row.Args) >= row.NeedCount)
            return 0;

        if (type == GlobalEventSub.PointRange)
        {
            var point = assets.Unlocks.PointRange(eventId)!;
            var report = Map.ReportPointRange(point);
            if (report == PointRangeReport.OutsideRange)
                return (int)EnmTextCode.EnmTextAchievementInvalidEvent;
            if (report == PointRangeReport.AlreadyReported)
                return 0;
        }

        RecordProgress([new(type, row.NeedCount, row.Args)], 1);
        return 0;
    }

    private ulong CurrentGlobalProgress(GlobalEventSub type, IReadOnlyList<string> args)
    {
        var first = args.Count > 0 && ulong.TryParse(UnlockAssets.Normalize(args[0]), NumberStyles.None,
            CultureInfo.InvariantCulture, out var parsed) ?
            parsed :
            0;

        return type switch {
            GlobalEventSub.PlayerLv => Progress.TeamLevel,
            GlobalEventSub.BalatroLevelPassCount => BalatroPassedProgress(args),
            GlobalEventSub.AbyssTotalStar => first <= uint.MaxValue ? Abyss.Stars((uint)first) : 0,
            GlobalEventSub.AbyssLayerPassCount when args.Count == 2 && first <= uint.MaxValue
                && uint.TryParse(UnlockAssets.Normalize(args[1]), out var layerId) =>
                assets.Abyss.Layers((uint)first).FirstOrDefault(layer => layer.Id == layerId) is {} layer
                    ? Abyss.Layer(layer.AbyssId, layer.LayerIndex).Clears : 0,
            GlobalEventSub.AbyssHighestLayer => first <= uint.MaxValue ? Abyss.Highest((uint)first) : 0,
            GlobalEventSub.NewbieStage => first == 0 ? checked((ulong)Newbies.Save.ClaimedStages.Count)
                : first <= uint.MaxValue && Newbies.StageClaimed((uint)first) ? 1u : 0u,
            // The argument is a row of P_WorldSkillTreeNodeLevelTable: one node at one level.
            GlobalEventSub.WorldSkillNodeLevel => first <= uint.MaxValue && assets.WorldSkills.LevelRow((uint)first) is {} skill
                                                                         && WorldSkills.Level(skill.NodeId) >= skill.Level ? 1u : 0u,
            GlobalEventSub.MotiveLvUp => checked((ulong)Motives.All.Count(row => row.Level >= first)),
            GlobalEventSub.EquipMotiveRare => checked((ulong)Motives.All.Count(row => row.EquipedTarget != 0
                                                                                      && (first == 0 ||
                                                                                          (Rarity)assets.Motives.Rarity(row.MotiveId) >=
                                                                                          (Rarity)first))),
            GlobalEventSub.AccumulativedTeleportPoint => checked((ulong)Map.UnlockedTeleports.Count),
            GlobalEventSub.SubRegionProgress => first <= uint.MaxValue ? RegionProgress.SubRegionsAtPercent((uint)first) : 0,
            GlobalEventSub.Exploration => RegionProgress.CompletionPercent(first),
            GlobalEventSub.FinishTaskTagCount => checked((ulong)Tasks.Finished.Count(task =>
                args.Count == 0 || UnlockAssets.NumericArgs(args)
                    .Any(tag => tag <= uint.MaxValue && assets.Tasks.HasTag(task.Type, task.Id, (uint)tag)))),
            GlobalEventSub.UnlockWindRoad => WindRoads.Progress(args),
            GlobalEventSub.FirstLockPicking => LockPicking.Save.Successes > 0 ? 1u : 0u,
            GlobalEventSub.HorseRaceFinish => HorseRaces.CompletedTracks,
            GlobalEventSub.CoffeeFinishLevel => first <= uint.MaxValue ? Coffee.Completed((uint)first) : 0,
            GlobalEventSub.HuntFinish => first <= uint.MaxValue ? Hunts.Completed((uint)first) : 0,
            GlobalEventSub.CurrencyGainTotal when first == (uint)MoneyType.IntelCoin => Houses.System.IntelExperience,
            GlobalEventSub.InteriorUnlockButlerSkill => first == 0 ?
                (ulong)assets.Butlers.Groups.Count(group => Butlers.Level(group, Houses.IsOwned) > 0) :
                first <= uint.MaxValue && Butlers.Level((uint)first, Houses.IsOwned) > 0 ?
                    1u :
                    0u,
            GlobalEventSub.InteriorCollectFurniture => Furniture.Inventory(Houses.IsOwned)
                .Where(row => assets.Furniture.Matches(row.FurnitureId, args))
                .Aggregate(0UL, (total, row) => total + row.Count),
            GlobalEventSub.InteriorBuyHouse => (ulong)assets.Butlers.Houses.Count(house => Houses.IsOwned(house)
                                                                                           && (args.Count == 0 ||
                                                                                               InteriorTaskAssets.MatchesComparison(args[0],
                                                                                                   (uint)assets.Butlers.Interior(house)!
                                                                                                       .SizeType))),
            GlobalEventSub.InteriorInviteResident => (ulong)Butlers.Production.Residents.Sum(row => row.Characters.Count),
            GlobalEventSub.AppointmentUnlock => UnlockedAppointmentCount(),
            GlobalEventSub.AffinityLevelCharCount => (ulong)Characters.All.Count(character =>
                assets.Affinity.Level(character.CharacterId, 1) is not null && Affinities.Level(character.InstId) >= first),
            GlobalEventSub.AffinityGiftCharCount => (ulong)Affinities.Save.Characters.Count(character => character.TotalGifts >= Math.Max(first, 1)),
            GlobalEventSub.AffinityAssistantPosCount => (ulong)Affinities.Save.VisitedAssistantPositions.Count,
            GlobalEventSub.AffinityAssistantStreakDay => Affinities.Save.BestOfficeInviteStreak,
            GlobalEventSub.AffinityMemoirCount => first == 0 ?
                Affinities.Save.Characters.Select(row => (ulong)row.Visits.Memories.Count).DefaultIfEmpty().Max() :
                (ulong)Characters.All.Where(row => row.CharacterId == first).Sum(row => Affinities.Get(row.InstId).Visits.Memories.Count),
            GlobalEventSub.AffinityCoupleActionCount => first == 0 ?
                Affinities.Save.Characters.Select(row => (ulong)row.Visits.TotalCoupleActions).DefaultIfEmpty().Max() :
                Characters.All.Where(row => row.CharacterId == first)
                    .Aggregate(0UL, (sum, row) => sum + Affinities.Get(row.InstId).Visits.TotalCoupleActions),
            GlobalEventSub.AffinityGiftCount => Affinities.Save.Characters.Aggregate(0UL, (sum, character) => sum + character.TotalGifts),
            GlobalEventSub.AffinityGiftDailyCount => first == 0 ?
                Affinities.Save.Characters.Aggregate(0UL, (sum, character) => sum + character.DailyTotalGifts) :
                (ulong)Characters.All.Where(character => character.CharacterId == first)
                    .Sum(character => (long)Affinities.Get(character.InstId).DailyTotalGifts),
            GlobalEventSub.AffinityGiftCountToChar => (ulong)Characters.All.Where(character => character.CharacterId == first)
                .Sum(character => (long)Affinities.Get(character.InstId).TotalGifts),
            GlobalEventSub.VehicleSkin => first == 0 ? (ulong)Vehicles.State.Skins.Count :
                first <= uint.MaxValue && Vehicles.HasSkin((uint)first) ? 1u : 0u,
            GlobalEventSub.PlayerLoginDays => SignIn.AttendanceDays,
            GlobalEventSub.WorldLv => Progress.EarnedWorldLevel,
            GlobalEventSub.UrbanMemoryLv => first == 0 ?
                assets.Memories.Districts.Select(row => (ulong)Memories.District(row.Id).Level).DefaultIfEmpty().Max() :
                first <= uint.MaxValue ?
                    Memories.District((uint)first).Level :
                    0,
            GlobalEventSub.RoleLvUp => (ulong)Characters.All.Count(character => character.Level >= first),
            GlobalEventSub.RookieGuideStart => first <= uint.MaxValue && Guides.Rookie((uint)first)?.HasStarted == true ? 1u : 0u,
            GlobalEventSub.RookieGuideComplete => first <= uint.MaxValue && Guides.Rookie((uint)first)?.IsComplete == true ? 1u : 0u,
            GlobalEventSub.Task => first <= uint.MaxValue && Tasks.Finished.Any(task => task.Id == (uint)first) ? 1u : 0u,
            GlobalEventSub.FinishTaskCount => (ulong)UnlockAssets.NumericArgs(args).Count(id => Tasks.Finished.Any(task => task.Id == id)),
            GlobalEventSub.TaskStep => HasReachedTaskStep(first, completed: true) ? 1u : 0u,
            GlobalEventSub.AcceptTaskStep => HasReachedTaskStep(first, completed: false) ? 1u : 0u,
            GlobalEventSub.AcceptTask => first <= uint.MaxValue && (Tasks.Finished.Any(task => task.Id == (uint)first)
                                                                    || Tasks.Processing.Keys.Any(task => task.Id == (uint)first)) ?
                1u :
                0u,
            GlobalEventSub.AddHouseAny => (ulong)Houses.OwnedCount,
            GlobalEventSub.HouseTargetGroupFinish => first <= uint.MaxValue && Houses.TargetGroupComplete((uint)first) ? 1u : 0u,
            GlobalEventSub.IntelCenterLv => Houses.System.IntelLevel,
            GlobalEventSub.DailyMissionActivePoint => DailyMissions.ActivePoint,
            GlobalEventSub.CaseEnding or GlobalEventSub.CaseStageFinish or GlobalEventSub.CaseUnlockType
                or GlobalEventSub.CaseTypeAnyEnding or GlobalEventSub.CaseTypeMultiAnyEnding => Cases.Progress(type, args),
            GlobalEventSub.HasCharacter => first <= uint.MaxValue && Characters.All.Any(character => character.CharacterId == (uint)first) ?
                1u :
                0u,
            _ => CurrentAchievementProgress(type, args, first)
        };
    }

    private bool HasReachedTaskStep(ulong step, bool completed)
    {
        foreach (var task in Tasks.Finished)
            if (assets.Tasks.Steps(task.Type, task.Id).Contains(step))
                return true;

        foreach (var pair in Tasks.Processing)
        {
            var steps = assets.Tasks.Steps(pair.Key.Type, pair.Key.Id);
            if (!steps.Contains(step)) continue;

            var target = assets.Tasks.StepIndex(pair.Key.Type, pair.Key.Id, step);
            var current = assets.Tasks.StepIndex(pair.Key.Type, pair.Key.Id, pair.Value.CurrentStep.StepId);
            return completed ? current > target : current >= target;
        }
        return false;
    }
}
