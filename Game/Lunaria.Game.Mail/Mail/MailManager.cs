using Lunaria.Common.Tracking;
using Google.Protobuf;
using Lunaria.Game.Logging;
using Lunaria.Game.Resources;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.Game.Mail;

public sealed partial class MailManager(GameData assets) : TrackedObject
{
    private static readonly ILogger Log = GameLog.Create("Lunaria.Game.Mail");

    private readonly TrackedSortedDictionary<uint, MailEntry> __tracked_mails = [];
    [Tracked]
    private partial TrackedSortedDictionary<uint, MailEntry> _mails { get; }
    public IReadOnlyList<uint> ChangedIds => _mails.Changes.ChangedKeys.Cast<uint>().ToArray();

    public IReadOnlyList<MailEntry> Entries => _mails.Values.ToList();

    public int Count => _mails.Count;
    public bool IsEmpty => _mails.Count == 0;

    public int BoxCap => Math.Min(assets.GlobalConfig.MailMaxSaveCount, (int)EnmSizeLimit.MaxMailboxSaveLen);

    public bool CanSend(int count) => count > 0 && count <= BoxCap - Count
        + _mails.Values.Count(mail => mail.Open && !mail.Important && !mail.HasUnclaimed);

    public void Load(IEnumerable<MailEntry> persisted)
    {
        _mails.Clear();

        foreach (var mail in persisted)
        {
            if (mail.MailId == 0)
                continue;

            if (mail.TemplateId != 0 && !assets.Mail.Exists(mail.TemplateId))
                continue;

            _mails[mail.MailId] = mail with {
                Items = mail.Items.Where(grant => grant.ItemId != 0 && grant.Count != 0).ToList()
            };
            foreach (var survey in mail.Questionnaires.Where(survey => survey.Completed && survey.SurveyId != 0))
                _completedSurveys.Add(survey.SurveyId);
        }

        AcceptLoadedState();
    }

    public MailEntry? Get(uint mailId) => _mails.GetValueOrDefault(mailId);

    /// <summary>Negative counts pull newer mail; nonnegative counts pull older mail from the cursor.</summary>
    public IReadOnlyList<MailEntry> List(uint fromMailId, int count)
    {
        if (count < 0)
            return _mails.Values.Where(mail => mail.MailId > fromMailId).OrderBy(mail => mail.MailId).Take(BoxCap).ToList();
        var take = count == 0 ? BoxCap : Math.Min(count, BoxCap);
        return _mails.Values.Where(mail => fromMailId == 0 || mail.MailId < fromMailId)
            .OrderByDescending(mail => mail.MailId).Take(take).ToList();
    }

    public IReadOnlyList<MailData> ListData(uint fromMailId, int count) =>
        List(fromMailId, count).Select(ToMailData).ToList();

    public MailData ToMailData(MailEntry entry)
    {
        var data = new MailData {
            MailId = entry.MailId,
            Important = entry.Important,
            Open = entry.Open,
            Time = entry.Time,
            TemplateId = entry.TemplateId,
            HasRcvAttach = entry.HasRcvAttach,
            Type = entry.Type,
            // The client drops any mail whose expiry is in the past, so zero cannot mean "never" on the wire.
            ExpireTime = entry.ExpireTime == 0 ? uint.MaxValue : entry.ExpireTime,
            TemplateContentParams = { entry.TemplateContentParams.Select(param => new MailTemplateContentParam {
                Param = ByteString.CopyFromUtf8(param)
            }) },
            Questionnaires = { entry.Questionnaires.Select(survey => new MailQuestionnaire {
                SurveyId = survey.SurveyId, Language = ByteString.CopyFromUtf8(survey.Language),
                Title = ByteString.CopyFromUtf8(survey.Title), Url = ByteString.CopyFromUtf8(survey.Url),
                Completed = survey.Completed || _completedSurveys.Contains(survey.SurveyId)
            }) },
            Contents = { entry.Contents.Select(content => new MailContent {
                Language = ByteString.CopyFromUtf8(content.Language),
                Title = ByteString.CopyFromUtf8(content.Title),
                From = ByteString.CopyFromUtf8(content.From),
                Content = ByteString.CopyFromUtf8(content.Content)
            }) }
        };

        foreach (var grant in entry.Items)
        {
            data.Items.Add(new ItemIdCount { ItemId = grant.ItemId, Count = grant.Count });
        }
        return data;
    }
}
