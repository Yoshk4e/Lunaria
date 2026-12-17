using Msg;
using Lunaria.Common.Tracking;

namespace Lunaria.Game.Mail;

public sealed partial class MailManager
{
    private readonly TrackedSet<uint> __tracked_completedSurveys = [];
    [Tracked]
    private partial TrackedSet<uint> _completedSurveys { get; }

    public IReadOnlyList<uint> CompletedSurveys => _completedSurveys.Order().ToArray();

    public void LoadCompletedSurveys(IEnumerable<uint> ids)
    {
        _completedSurveys.Clear();
        foreach (var id in ids.Where(id => id != 0)) _completedSurveys.Add(id);
    }

    public SCWjCompletionQueryRsp QuerySurveys(IReadOnlyList<uint> ids) => new() {
        Result = 0,
        Items = { ids.Select(id => new WjCompletionItem {
            SurveyId = id, Completed = _completedSurveys.Contains(id)
        }) }
    };

    public IReadOnlyList<uint> CompleteSurveys(IEnumerable<uint> ids)
    {
        var changed = ids.Where(id => id != 0 && !_completedSurveys.Contains(id)).Distinct().ToArray();
        var requested = changed.ToHashSet();
        foreach (var id in changed) _completedSurveys.Add(id);
        foreach (var mail in _mails.Values.ToArray())
        {
            var surveys = mail.Questionnaires.Select(survey => {
                if (survey.Completed || !requested.Contains(survey.SurveyId)) return survey;
                return survey with { Completed = true };
            }).ToArray();
            if (!surveys.SequenceEqual(mail.Questionnaires))
                _mails[mail.MailId] = mail with { Questionnaires = surveys };
        }
        return changed.Order().ToArray();
    }
}
