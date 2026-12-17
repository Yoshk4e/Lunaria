using System.Globalization;
using Google.Protobuf;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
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
        var current = GlobalEvents.Query(CurrentGlobalProgress);
        if (_lastUnlockSnapshot is null || !current.UnlockConditionList.SequenceEqual(_lastUnlockSnapshot.UnlockConditionList))
            _changes.Add(new SCUnlockConditionUpdateNtf { UnlockConditionList = { current.UnlockConditionList } });
        if (_lastUnlockSnapshot is null || !current.UnlockFeatureList.SequenceEqual(_lastUnlockSnapshot.UnlockFeatureList))
            _changes.Add(new SCUnlockFeatureUpdateNtf { UnlockFeatureList = { current.UnlockFeatureList } });
        _lastUnlockSnapshot = current.Clone();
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

    private ulong CurrentGlobalProgress(GlobalEventSub type, IReadOnlyList<string> args)
    {
        var first = args.Count > 0 && ulong.TryParse(UnlockAssets.Normalize(args[0]), NumberStyles.None,
            CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        return type switch {
            GlobalEventSub.PlayerLv => Progress.TeamLevel,
            GlobalEventSub.PlayerLoginDays => SignIn.AttendanceDays,
            GlobalEventSub.WorldLv => Progress.EarnedWorldLevel,
            GlobalEventSub.RoleLvUp => (ulong)Characters.All.Count(character => character.Level >= first),
            GlobalEventSub.RookieGuideStart => first <= uint.MaxValue && Guides.Rookie((uint)first)?.HasStarted == true ? 1u : 0u,
            GlobalEventSub.RookieGuideComplete => first <= uint.MaxValue && Guides.Rookie((uint)first)?.IsComplete == true ? 1u : 0u,
            GlobalEventSub.Task => first <= uint.MaxValue && Tasks.Finished.Any(task => task.Id == (uint)first) ? 1u : 0u,
            GlobalEventSub.FinishTaskCount => (ulong)UnlockAssets.NumericArgs(args).Count(id => Tasks.Finished.Any(task => task.Id == id)),
            GlobalEventSub.TaskStep => HasReachedTaskStep(first, completed: true) ? 1u : 0u,
            GlobalEventSub.AcceptTaskStep => HasReachedTaskStep(first, completed: false) ? 1u : 0u,
            GlobalEventSub.AcceptTask => first <= uint.MaxValue && (Tasks.Finished.Any(task => task.Id == (uint)first)
                || Tasks.Processing.Keys.Any(task => task.Id == (uint)first)) ? 1u : 0u,
            GlobalEventSub.AddHouseAny => (ulong)Houses.Houses.Count,
            GlobalEventSub.DailyMissionActivePoint => DailyMissions.ActivePoint,
            GlobalEventSub.CaseEnding or GlobalEventSub.CaseStageFinish or GlobalEventSub.CaseUnlockType
                or GlobalEventSub.CaseTypeAnyEnding or GlobalEventSub.CaseTypeMultiAnyEnding => Cases.Progress(type, args),
            GlobalEventSub.HasCharacter => first <= uint.MaxValue && Characters.All.Any(character => character.CharacterId == (uint)first) ? 1u : 0u,
            _ => CurrentAchievementProgress(type, args, first)
        };
    }

    private bool HasReachedTaskStep(ulong step, bool completed)
    {
        foreach (var task in Tasks.Finished)
            if (assets.Tasks.Steps(task.Type, task.Id).Contains(step)) return true;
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
