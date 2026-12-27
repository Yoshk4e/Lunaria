using Lunaria.Game.Mail;
using Lunaria.Game.Player.Gameplay;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private void CollectExpiredBattleChests(DateTimeOffset now, bool notifyRemoval)
    {
        var removed = new SCCollectionDataNtf();
        foreach (var chest in Collections.PendingBattleChests)
        {
            if (!Mails.CanSend(1))
                break;

            var template = assets.Collections.Get(chest.Cfg);
            if (template is null || template.AutoCollectTime == 0 ||
                now - chest.StatusTime < TimeSpan.FromSeconds(template.AutoCollectTime) ||
                !assets.Collections.CanResolveRewards(chest.Cfg) || CheckCollectionStamina(template, now) != 0)
                continue;

            var rewards = assets.Collections.Rewards(chest.Cfg, RandomSources.Loot);
            if (rewards.Count == 0 || rewards.Count > (int)EnmSizeLimit.MaxMailAttachmentsLen ||
                Limits.Consume(assets.Collections.RewardLimitGroup(chest.Cfg), count: 1, now) != 0)
                continue;

            var (mail, evicted) = Mails.SendSystem(Guid, rewards, important: false, now.ToUnixTimeSeconds(),
                [new MailText("en_US", "Battle chest rewards", "Lunaria", "Your unclaimed battle chest rewards are attached.")]);
            if (mail is null)
                throw new InvalidOperationException("Reserved battle chest mail could not be delivered.");

            SpendCollectionStamina(template, now);
            if (Collections.ApplyCollected(chest.Uniq, now).Code != 0)
                throw new InvalidOperationException("Battle chest changed after validation.");

            Gameplay.Publish(new CollectionGathered(template.CollectionType, chest.Cfg, chest.Block));

            var update = new SCMailAddDelNft { AddMails = { Mails.ToMailData(mail) } };
            if (evicted is {} id) update.DelMailIds.Add(id);
            _changes.Add(update);
            removed.DeleteUid.Add(chest.Uniq);
        }

        if (notifyRemoval && removed.DeleteUid.Count > 0)
            _changes.Add(removed);
    }
}
