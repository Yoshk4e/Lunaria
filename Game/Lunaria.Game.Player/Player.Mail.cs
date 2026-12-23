using Lunaria.Common.Tracking;
using Lunaria.Game.Logging;
using Lunaria.Game.Mail;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private readonly TrackedList<IReadOnlyList<ItemGrant>> __tracked_pendingRewardMail = [];
    [Tracked]
    private partial TrackedList<IReadOnlyList<ItemGrant>> _pendingRewardMail { get; }

    /// <summary>Save rewards with the operation that earned them while they wait for mailbox space.</summary>
    public IReadOnlyList<IReadOnlyList<ItemGrant>> PendingRewardMail => _pendingRewardMail;

    public IReadOnlyList<MailData> MailData(uint from, int count)
    {
        using var operationTime = BeginOperation();
        ExpireMailBeforeClaim();
        return Mails.ListData(from, count);
    }

    public int ReadMail(uint id)
    {
        using var operationTime = BeginOperation();
        ExpireMailBeforeClaim();
        return Mails.MarkRead(id) ? 0 : (int)EnmTextCode.EnmTextMailNotFound;
    }

    public int DeleteMail(uint id)
    {
        using var operationTime = BeginOperation();
        ExpireMailBeforeClaim();
        return Mails.Delete(id);
    }

    public IReadOnlyList<uint> DeleteReadMail()
    {
        using var operationTime = BeginOperation();
        ExpireMailBeforeClaim();
        return Mails.DeleteAllRead();
    }

    public SCWjCompletionQueryRsp MailSurveyData(IReadOnlyList<uint> ids) => Mails.QuerySurveys(ids);

    public void CompleteMailSurveys(IEnumerable<uint> ids)
    {
        using var operationTime = BeginOperation();
        var changed = Mails.CompleteSurveys(ids);
        if (changed.Count > 0) _changes.Add(new SCWjCompletionNtf { SurveyIds = { changed } });
    }

    internal void LoadPendingRewardMail(IEnumerable<IReadOnlyList<ItemGrant>> pending)
    {
        _pendingRewardMail.Clear();
        _pendingRewardMail.AddRange(pending.Select(batch => (IReadOnlyList<ItemGrant>)batch.ToArray()));
    }

    public (int Code, RewardDelivery? Delivery) ClaimMailAttachments(uint mailId)
    {
        using var operationTime = BeginOperation();
        ExpireMailBeforeClaim();
        var claim = Mails.BeginClaim(mailId);

        if (!claim.Ok)
            return (claim.Code, null);

        var delivery = GrantWithoutOverflowMail(claim.Attachments, EnmItemReason.EnmItemChangeMail);
        Mails.ResolveClaim(mailId, delivery.Undelivered);
        return (delivery.Undelivered.Count == 0 ? 0 : (int)EnmTextCode.EnmTextMailPartialClaimed, PresentRewards(delivery));
    }

    public (int Code, IReadOnlyList<uint> ClaimedIds, RewardDelivery Delivery) ClaimAllMailAttachments()
    {
        using var operationTime = BeginOperation();
        ExpireMailBeforeClaim();
        Mails.MarkAllRead();
        var claimable = Mails.Claimable();

        if (claimable.Count == 0)
            return ((int)EnmTextCode.EnmTextMailAttachmentEmpty, [], RewardDelivery.Empty);

        var claimed = new List<uint>();
        var deliveries = new List<RewardDelivery>();

        foreach (var entry in claimable)
        {
            var delivery = GrantWithoutOverflowMail(entry.Items, EnmItemReason.EnmItemChangeMail);
            Mails.ResolveClaim(entry.MailId, delivery.Undelivered);
            deliveries.Add(PresentRewards(delivery));
            if (delivery.Undelivered.Count == 0) claimed.Add(entry.MailId);
        }
        var combined = RewardDelivery.Combine(deliveries);
        return (combined.Undelivered.Count == 0 ? 0 : (int)EnmTextCode.EnmTextMailPartialClaimed, claimed, combined);
    }

    private void ExpireMailBeforeClaim()
    {
        var expired = Mails.SweepExpired(UtcNow.ToUnixTimeSeconds());
        if (expired.Count > 0) _changes.Add(new SCMailAddDelNft { DelMailIds = { expired } });
    }

    public RewardDelivery GrantRewards(IEnumerable<ItemGrant> grants, EnmItemReason reason)
    {
        using var operationTime = BeginOperation();
        SettleHouseProduction(UtcNow);
        var delivery = GrantWithoutOverflowMail(grants, reason);
        if (delivery.Undelivered.Count == 0) return PresentRewards(delivery);

        Log.Flag("grant reason {Reason} left {Count} undelivered items, sending overflow mail", reason, delivery.Undelivered.Count);

        if (!TrySendOverflowMail(delivery.Undelivered, UtcNow))
        {
            _pendingRewardMail.Add(delivery.Undelivered.ToArray());

            Log.Flag("overflow mail failed too, deferring {Count} items to the next mailbox sweep", delivery.Undelivered.Count);
            return PresentRewards(delivery with { Deferred = delivery.Undelivered, Undelivered = [] });
        }
        return PresentRewards(delivery with { Mailed = delivery.Undelivered, Undelivered = [] });
    }

    /// <summary>
    /// Buff items flagged AutoUse, such as the dishes of the buff shops, take effect on the current team when received
    /// instead of staying in the bag. Their UseLimit is 1, so each item is used on its own.
    /// </summary>
    private void UseAutoBuffItems(IEnumerable<ItemGrant> stored)
    {
        foreach (var grant in stored.Where(grant => assets.Items.Get(grant.ItemId) is
                     { AutoUse: true, UseType: (int)ItemUseType.AddBuffEffect }).ToList())
        {
            for (ulong used = 0; used < grant.Count; used++)
            {
                var outcome = UseItem(grant.ItemId, 1, []);

                if (outcome.Code != 0)
                {
                    Log.Flag("auto use of buff item {ItemId} failed with code {Code}", grant.ItemId, outcome.Code);
                    break;
                }
            }
        }
    }

    private void RetryPendingRewardMail(DateTimeOffset now)
    {
        while (_pendingRewardMail.Count > 0 && TrySendOverflowMail(_pendingRewardMail[0], now))
        {
            _pendingRewardMail.RemoveAt(0);
        }
    }

    private bool TrySendOverflowMail(IReadOnlyList<ItemGrant> grants, DateTimeOffset now)
    {
        var batches = grants.Chunk((int)EnmSizeLimit.MaxMailAttachmentsLen).ToArray();
        if (!Mails.CanSend(batches.Length) || !assets.Mail.Exists(assets.GlobalConfig.BagFullMailId)) return false;

        foreach (var batch in batches)
        {
            var (added, evicted) = Mails.SendFromTemplate(Guid, assets.GlobalConfig.BagFullMailId, batch, now.ToUnixTimeSeconds());
            if (added is null) throw new InvalidOperationException("Reserved overflow mail could not be delivered");

            var update = new SCMailAddDelNft { AddMails = { Mails.ToMailData(added) } };
            if (evicted is {} id) update.DelMailIds.Add(id);
            _changes.Add(update);
        }
        return true;
    }
}
