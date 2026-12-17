using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Guide;

public sealed partial class GuideManager
{
    private readonly TrackedSortedDictionary<uint, RookieGuideState> __tracked_rookies = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, RookieGuideState> _rookies { get; }
    private readonly TrackedSortedDictionary<uint, RookieGuideEvents> __tracked_rookieEvents = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, RookieGuideEvents> _rookieEvents { get; }

    public RookieGuideSave RookieSave => new(_rookies.Values.ToArray(), _rookieEvents.Values.ToArray());
    public RookieGuideState? Rookie(uint id) => _rookies.GetValueOrDefault(id);

    public void LoadRookies(RookieGuideSave? saved)
    {
        _rookies.Clear();
        _rookieEvents.Clear();
        foreach (var row in saved?.Guides ?? [])
            if (assets.RookieGuides.IsServerSaved(row.GuideId) && (row.StepId == 0 || assets.RookieGuides.HasStep(row.GuideId, row.StepId)))
                _rookies[row.GuideId] = row;
        foreach (var row in saved?.Events ?? [])
            if (assets.RookieGuides.IsServerSaved(row.GuideId))
                _rookieEvents[row.GuideId] = row with { Completed = row.Completed.Where(index => assets.RookieGuides.HasEvent(row.GuideId, index)).Distinct().Order().ToArray() };
    }

    public SCRookieGuideInfosRes RookieData() => new() {
        Result = 0, GuideInfos = { _rookies.Values.Select(ToRookieInfo) },
        EventCompleteInfos = { _rookieEvents.Values.Select(ToRookieEvents) }
    };

    public SCRookieGuideStepStartRes StartRookie(uint guide, uint step)
    {
        var response = new SCRookieGuideStepStartRes { GuideInfo = CurrentOrRequested(guide, step) };
        if (!assets.RookieGuides.IsServerSaved(guide) || !assets.RookieGuides.HasStep(guide, step))
            response.Result = (int)EnmTextCode.EnmTextWrongParam;
        else
        {
            var current = Rookie(guide);
            if (current?.IsComplete != true)
                _rookies[guide] = new RookieGuideState(guide, step, true, false, true);
            response.GuideInfo = CurrentOrRequested(guide, step);
        }
        return response;
    }

    public SCRookieGuideStepCompleteRes CompleteRookie(uint guide, uint step)
    {
        var response = new SCRookieGuideStepCompleteRes { GuideInfo = CurrentOrRequested(guide, step) };
        if (!assets.RookieGuides.IsServerSaved(guide) || step != 0 && !assets.RookieGuides.HasStep(guide, step))
            response.Result = (int)EnmTextCode.EnmTextWrongParam;
        else if (step != 0 && Rookie(guide) is not { HasStarted: true })
            response.Result = (int)EnmTextCode.EnmTextWrongParam;
        else
        {
            var complete = step == 0 || assets.RookieGuides.IsFinalStep(step) || Rookie(guide)?.IsComplete == true;
            _rookies[guide] = new RookieGuideState(guide, step, false, complete, true);
            response.GuideInfo = CurrentOrRequested(guide, step);
        }
        return response;
    }

    public SCRookieGuideEventModifyRes ModifyRookieEvents(uint guide, IReadOnlyList<uint> completed)
    {
        var response = new SCRookieGuideEventModifyRes {
            EventCompleteInfo = new RookieGuideEventCompleteInfo { GuideId = guide, IndexCompleted = { completed } }
        };
        if (!assets.RookieGuides.IsServerSaved(guide) || completed.Count > (int)EnmSizeLimit.MaxRookieGuideEventIndexLen
            || completed.Any(index => !assets.RookieGuides.HasEvent(guide, index)))
            response.Result = (int)EnmTextCode.EnmTextWrongParam;
        else
        {
            var row = new RookieGuideEvents(guide, completed.Distinct().Order().ToArray());
            _rookieEvents[guide] = row;
            response.EventCompleteInfo = ToRookieEvents(row);
        }
        return response;
    }

    private RookieGuideInfo CurrentOrRequested(uint guide, uint step)
    {
        var current = Rookie(guide);
        var data = current is null ? new RookieGuideInfo { GuideId = guide, StepId = step, IsStepStart = false, IsGuideComplete = false }
            : ToRookieInfo(current);
        data.StepId = step;
        return data;
    }

    private static RookieGuideInfo ToRookieInfo(RookieGuideState state) => new() {
        GuideId = state.GuideId, StepId = state.StepId, IsStepStart = state.IsStepStart, IsGuideComplete = state.IsComplete
    };
    private static RookieGuideEventCompleteInfo ToRookieEvents(RookieGuideEvents state) => new() {
        GuideId = state.GuideId, IndexCompleted = { state.Completed }
    };
}
