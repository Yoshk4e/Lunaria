using Google.Protobuf;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private RewardDelivery DeliverMonthCardPurchase(uint cardId, MonthCardPurchase purchase)
    {
        _changes.Add(new SCMonthCardDeliverNtf { Card = MonthCards.CardData(cardId) });
        foreach (var notification in DeliverMonthCardReward(cardId, purchase.Daily))
            _changes.Add(notification);
        return GrantRewards(purchase.Immediate, EnmItemReason.EnmItemChangeMonthcardCharge);
    }

    public IReadOnlyList<IMessage> SettleMonthCards(DateTimeOffset now)
    {
        using var operationTime = BeginOperation(now);
        var notifications = new List<IMessage>();

        MonthCards.SendDueExpiryNotices(now, template => Mails.CanSend(1)
            && NotifyMail(Mails.SendFromTemplate(Guid, template, now.ToUnixTimeSeconds())));

        foreach (var (cardId, grant) in MonthCards.DueDailyGrants(now))
            notifications.AddRange(DeliverMonthCardReward(cardId, grant));
        return notifications;
    }

    private IReadOnlyList<IMessage> DeliverMonthCardReward(uint cardId, IReadOnlyList<ItemGrant> grants)
    {
        var notifications = new List<IMessage>();

        if (grants.Count == 0)
            return notifications;

        var delivery = GrantRewards(grants, EnmItemReason.EnmItemChangeMonthcardDeliver);
        notifications.AddRange(delivery.Presentation);

        notifications.Add(new SCMonthCardDailyRewardNtf {
            CardId = cardId,
            Rewards = { grants.Select(grant => new ItemIdCount { ItemId = grant.ItemId, Count = grant.Count }) }
        });
        return notifications;
    }
}
