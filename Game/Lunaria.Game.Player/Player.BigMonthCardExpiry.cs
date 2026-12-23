using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void ReissueExpiredBigMonthCardRewards(DateTimeOffset now)
    {
        foreach (var period in assets.BigMonthCards.Periods.Where(row => row.End <= now && BigMonthCards.State(row.Row.Id).Level > 0))
        {
            var preview = BigMonthCards.PreviewRewards(period.Row.Id);
            if (preview.Result != 0) continue;

            var rewards = preview.Items.GroupBy(item => item.ItemId)
                .Select(group => new ItemGrant(group.Key, checked((uint)group.Sum(item => (long)item.Count)))).ToArray();
            var batches = rewards.Chunk((int)EnmSizeLimit.MaxMailAttachmentsLen).ToArray();
            // Keep the reward slots unclaimed until all required mailbox space is available.
            if (!Mails.CanSend(batches.Length)) continue;

            foreach (var batch in batches)
            {
                var sent = Mails.SendFromTemplate(Guid, assets.BigMonthCards.ExpiryMailTemplate, batch, now.ToUnixTimeSeconds());
                if (sent.Added is null) throw new InvalidOperationException("Reserved battle-pass expiry mail could not be delivered");

                var notification = new SCMailAddDelNft { AddMails = { Mails.ToMailData(sent.Added) } };
                if (sent.EvictedMailId is {} evicted) notification.DelMailIds.Add(evicted);
                _changes.Add(notification);
            }
            var claimed = BigMonthCards.ClaimRewards(period.Row.Id, 0, all: true);
            if (claimed.Result != 0) throw new InvalidOperationException("Delivered battle-pass expiry rewards could not be marked claimed");
        }
    }
}
