using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record NewspaperIssue(uint Period, IReadOnlyList<uint> Messages, IReadOnlyList<uint> Feedback);

public sealed record NewspaperSave
{
    public IReadOnlyList<uint> Messages { get; init; } = [];
    public IReadOnlyList<uint> Used { get; init; } = [];
    public IReadOnlyList<NewspaperIssue> History { get; init; } = [];
}

public sealed partial class NewspaperManager(NewspaperAssets assets) : TrackedObject
{
    private NewspaperSave __tracked_state = new();
    [Tracked] private partial NewspaperSave _state { get; set; }
    public NewspaperSave Save => _state;

    public IReadOnlyList<uint> Add(IEnumerable<uint> ids)
    {
        var added = ids.Except(_state.Messages).Order().ToArray();
        if (added.Length > 0) _state = _state with { Messages = _state.Messages.Concat(added).Order().ToArray() };
        return added;
    }

    public SCNewspaperAllRsp Query(DateTimeOffset now) => new() {
        PeriodId = assets.Period(now), StartTime = checked((uint)assets.StartTime),
        AvailableMessageIds = { _state.Messages.Except(_state.Used) }, NewsHistory = { _state.History.Select(ToProto) }
    };

    public int CheckPublish(IReadOnlyList<uint> messages, IReadOnlyList<uint> feedback, DateTimeOffset now)
    {
        var period = assets.Period(now);
        if (period == 0) return (int)EnmTextCode.EnmTextNewspaperPeriodNotOpen;
        if (_state.History.Any(row => row.Period == period)) return (int)EnmTextCode.EnmTextNewspaperAlreadyPublished;
        if (messages.Count != assets.SlotCount) return (int)EnmTextCode.EnmTextNewspaperSlotCount;
        if (messages.Distinct().Count() != messages.Count) return (int)EnmTextCode.EnmTextNewspaperDupMessage;
        if (messages.Any(id => !_state.Messages.Contains(id) || _state.Used.Contains(id))) return (int)EnmTextCode.EnmTextNewspaperNotOwned;

        return assets.ValidFeedback(messages, feedback) ? 0 : (int)EnmTextCode.EnmTextNewspaperFeedbackCount;
    }

    public NewspaperIssueArchive Publish(IReadOnlyList<uint> messages, IReadOnlyList<uint> feedback, DateTimeOffset now)
    {
        var issue = new NewspaperIssue(assets.Period(now), messages.ToArray(), feedback.ToArray());

        _state = _state with {
            Used = _state.Used.Concat(messages).Order().ToArray(),
            History = _state.History.Append(issue).TakeLast((int)EnmSizeLimit.MaxNewspaperHistoryNum).ToArray()
        };
        return ToProto(issue);
    }

    public void Load(NewspaperSave state)
    {
        if (state.Messages.Count > (int)EnmSizeLimit.MaxNewspaperMessageNum || state.Messages.Distinct().Count() != state.Messages.Count
                                                                            || state.Messages.Any(id => !assets.HasMessage(id)) ||
                                                                            state.Used.Distinct().Count() != state.Used.Count ||
                                                                            state.Used.Except(state.Messages).Any()
                                                                            || state.History.Count >
                                                                            (int)EnmSizeLimit.MaxNewspaperHistoryNum ||
                                                                            state.History.Select(row => row.Period).Distinct().Count() !=
                                                                            state.History.Count
                                                                            || state.History.Any(row => row.Period == 0 ||
                                                                                row.Messages.Count != assets.SlotCount ||
                                                                                row.Messages.Distinct().Count() != row.Messages.Count
                                                                                || row.Messages.Except(state.Used).Any() ||
                                                                                !assets.ValidFeedback(row.Messages, row.Feedback)))
            throw new InvalidDataException("Invalid saved newspaper state");

        _state = state;
        AcceptLoadedState();
    }

    private static NewspaperIssueArchive ToProto(NewspaperIssue row) => new()
        { PeriodId = row.Period, MessageIds = { row.Messages }, FeedbackConfigIds = { row.Feedback } };
}
