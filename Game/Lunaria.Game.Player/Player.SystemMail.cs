using Lunaria.Common.Tracking;
using Lunaria.Game.Mail;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private readonly TrackedSet<string> __tracked_receivedSystemMails = [];
    [Tracked]
    private partial TrackedSet<string> _receivedSystemMails { get; }

    public IReadOnlyList<string> ReceivedSystemMails => _receivedSystemMails.Order(StringComparer.Ordinal).ToArray();

    /// <summary>
    /// The client sorts mails by ID, so they leave in send order. A locked system or a full mailbox holds back the
    /// later mails until the next call.
    /// </summary>
    private void DeliverSystemMails(DateTimeOffset now)
    {
        foreach (var entry in assets.SystemMails.All)
        {
            if (entry.SendAt > now) return;
            if (_receivedSystemMails.Contains(entry.Id)) continue;
            if (!IsSystemUnlocked((uint)entry.UnlockedBy) || !SendLetter(entry.Mail, entry.Rewards, entry.SendAt, now)) return;

            _receivedSystemMails.Add(entry.Id);
        }
    }

    /// <summary>The client shows the send date, but the mail expires a number of days after its delivery.</summary>
    private bool SendLetter(MailLetter letter, IReadOnlyList<ItemGrant> rewards, DateTimeOffset sentAt, DateTimeOffset now)
    {
        if (!Mails.CanSend(1)) return false;

        var expireTime = letter.ExpirationDays == 0 ? 0 : (uint)now.AddDays(letter.ExpirationDays).ToUnixTimeSeconds();
        // The client falls back to the first text when its language is missing.
        return NotifyMail(Mails.SendSystem(Guid, rewards, letter.Important, sentAt.ToUnixTimeSeconds(),
            [new MailText("en_US", letter.Title, letter.From, letter.Content)], expireTime));
    }

    private bool NotifyMail((MailEntry? Added, uint? EvictedMailId) delivery)
    {
        if (delivery.Added is null) return false;

        var update = new SCMailAddDelNft { AddMails = { Mails.ToMailData(delivery.Added) } };
        if (delivery.EvictedMailId is { } id) update.DelMailIds.Add(id);
        _changes.Add(update);
        return true;
    }

    internal void LoadReceivedSystemMails(IEnumerable<string> ids)
    {
        _receivedSystemMails.Clear();
        foreach (var id in ids.Where(id => id.Length > 0)) _receivedSystemMails.Add(id);
    }
}
