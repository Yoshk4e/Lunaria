using Lunaria.Common.Tracking;
using Google.Protobuf;
using Lunaria.Game.Player.Gameplay;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    [Untracked]
    private DateTimeOffset? _lastTimeSettlement;

    public IReadOnlyList<IMessage> AdvanceTime(DateTimeOffset now)
    {
        using var operationTime = BeginOperation(now);
        // Moving the system clock backward must not reset daily counters.
        if (_lastTimeSettlement is { } previous && now < previous) return [];

        _lastTimeSettlement = now;
        ExpireInventory(now);
        var messages = new List<IMessage>();
        if (Progress.Regenerate(now) > 0) Gameplay.Publish(new StaminaChanged(Progress.Stamina));

        var expiredBuffs = Buffs.Sweep(now);
        if (expiredBuffs.Count > 0) Gameplay.Publish(new BuffsChanged([], expiredBuffs));
        var expiredMail = Mails.SweepExpired(now.ToUnixTimeSeconds());
        if (expiredMail.Count > 0) messages.Add(new SCMailAddDelNft { DelMailIds = { expiredMail } });
        RetryPendingRewardMail(now);
        DeliverSystemMails(now);
        ReissueExpiredBigMonthCardRewards(now);
        RetryStoredCreatures();
        RetryStoredMotives(now);

        if (DailyMissions.AdvanceTime(now))
            messages.Add(new SCDailyMissionNtf { Data = DailyMissions.ToDailyMissionData(now) });

        if (Limits.Refresh(now) > 0)
            messages.Add(new SCLimitGroupNtf { Groups = { Limits.Groups(now) } });

        if (RespawnedCollections(now) is { } respawned) messages.Add(respawned);
        messages.AddRange(RespawnedPatrols(now));
        messages.AddRange(AdvanceExposeDay());
        messages.AddRange(RefreshDueHuntBoards(now));
        if (LockPicking.Settle(WorldSkills.LockPinDurability, now)) messages.Add(new SCLockPickingUpdateNtf { Info = LockPicking.Info() });
        SettleHouseProduction(now);
        if (HouseShopCrossDay(now) is { } shop) messages.Add(shop);
        SettleButlers();
        RefreshAffinityDay();
        ReconcileAffinityDates();
        RefreshLetters();

        if (IntelRisk.Settle(now, Butlers.Scalar(Resources.Tables.ButlerSkillEffect.IntelStaminaLimit, Houses.IsOwned)))
            messages.Add(IntelRiskNotification());

        CollectExpiredBattleChests(now, notifyRemoval: true);
        messages.AddRange(SettleMonthCards(now));

        if (TasksBootstrapped)
            foreach (var outcome in SettleServerTargets())
                messages.AddRange(outcome.AllNotifications);
        RefreshSignInAttendance();
        RefreshMultiRewards();
        BigMonthCards.Refresh(now);
        RefreshActivitySnapshot();
        RefreshGlobalUnlocks();
        return messages;
    }
}
