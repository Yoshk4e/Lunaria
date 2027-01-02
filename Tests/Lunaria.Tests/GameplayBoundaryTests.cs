using Lunaria.Game.Motives;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Tasks;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class GameplayBoundaryTests(BundledGameplayFixture fixture)
{
    private GameData Assets => fixture.Data;

    private Player Fresh()
    {
        var player = new Player(1, Assets);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        return player;
    }

    [Fact]
    public void AchievementClaim_PaysOnlyOnceForDuplicateIdsAndRejectsReplay()
    {
        var player = Fresh();
        var row = Assets.Achievements.All.First();
        player.Achievements.Reconcile((_, _) => ulong.MaxValue, player.UtcNow);
        Assert.NotEqual(0, player.ClaimAchievementRewards([uint.MaxValue], []).Response.Result);
        Assert.Empty(player.DrainGameplayChanges());

        var result = player.ClaimAchievementRewards([row.Id, row.Id], []);
        Assert.Equal(row.Id, Assert.Single(result.Response.AllAchievementIds));
        Assert.Equal(0, result.Response.Result);
        Assert.True(result.Delivery.HasChanges);
        Assert.NotEmpty(result.Delivery.Presentation);
        Assert.NotEmpty(player.DrainGameplayChanges());
        Assert.NotEqual(0, player.ClaimAchievementRewards([row.Id], []).Response.Result);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void DailyClaims_PreserveExperiencePerReward_AndDoNotReplay()
    {
        var player = Fresh();
        player.DailyMissions.Load(player.UtcNow.ToUnixTimeSeconds(),
            Assets.DailyMissions.Missions.Select(mission => new Game.Player.Managers.DailyMissionState(mission.Id, uint.MaxValue, true)), []);
        var eligible = Assets.DailyMissions.Rewards.Where(row => row.NeedActivePoint <= player.DailyMissions.ActivePoint).ToList();
        Assert.True(eligible.Count > 1);
        var expected = (uint)eligible.Count * player.TeamExpFor(EnmItemReason.EnmItemChangeDailyMissionReward);
        var before = player.LevelData();

        var delivery = player.ClaimDailyMissionRewards();

        Assert.True(delivery.HasChanges);
        Assert.Equal(eligible.Count, player.DailyMissions.ClaimedRewards.Count);
        ulong spentOnLevels = 0;
        for (var level = before.TeamLevel; level < player.Progress.TeamLevel; level++)
            spentOnLevels += Assets.Progression.TeamExpToAdvance(level)!.Value;
        Assert.Equal((ulong)before.TeamExp + expected + delivery.TeamExpFromItems,
            spentOnLevels + player.Progress.TeamExp);
        player.DrainGameplayChanges();
        Assert.False(player.ClaimDailyMissionRewards().HasChanges);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void BattlePassClaim_PaysAndPublishesClaimedPrefixOnce()
    {
        var player = Fresh();
        player.BattlePasses.AddExp(1001, 150);
        var result = player.ClaimBattlePassAwards(1001);
        Assert.Equal(0, result.Code);
        Assert.NotEmpty(result.Items);
        var notification = Assert.Single(player.DrainGameplayChanges().OfType<SCBattlePassNtf>());
        Assert.Equal(player.BattlePasses.NotificationOf(1001), notification.Data);
        Assert.NotEqual(0, player.ClaimBattlePassAwards(1001).Code);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void SignInClaim_PaysWithoutASecondGrantCall()
    {
        var player = Fresh();
        player.SignIn.Attend(id => id == 1001, player.UtcNow);
        var result = player.ClaimSignInReward(1001);
        Assert.Equal(0, result.Response.Result);
        Assert.NotEmpty(result.Response.RewardItems);
        Assert.True(result.Delivery.HasChanges);
        Assert.NotEmpty(player.DrainGameplayChanges());
        Assert.NotEqual(0, player.ClaimSignInReward(1001).Response.Result);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void RegionClaim_PaysEveryEligibleThresholdOnce()
    {
        var player = Fresh();
        var id = Assets.RegionProgress.TrackedSubRegions.First(id => Assets.RegionProgress.Rewards(id).Count > 0
            && Assets.RegionProgress.Sequences(id).Any(s => Assets.RegionProgress.SequenceRow(id, s)?.ParamNum > 0));
        Assert.NotEqual(0, player.ClaimRegionRewards(id).Code);
        foreach (var sequence in Assets.RegionProgress.Sequences(id))
            player.RegionProgress.SetSequence(id, sequence, (uint)(Assets.RegionProgress.SequenceRow(id, sequence)?.ParamNum ?? 0));
        var eligible = player.RegionProgress.EligibleRewards(id);
        Assert.NotEmpty(eligible);
        var result = player.ClaimRegionRewards(id);
        Assert.Equal(0, result.Code);
        Assert.Equal(eligible.Select(r => r.PrograssValue), result.Values);
        Assert.True(result.Delivery.HasChanges);
        player.DrainGameplayChanges();
        Assert.NotEqual(0, player.ClaimRegionRewards(id).Code);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void MotiveDecompose_PaysRecycleBeforeReturning_AndRejectsReplay()
    {
        var player = Fresh();
        player.Motives.Load([new MotiveState { UniqId = 1, MotiveId = 12031001, ItemId = 12031001, Exp = 1 }]);
        Assert.Equal((int)EnmTextCode.EnmTextMotiveDecomposeDeveloped, player.DecomposeMotives([1]).Code);
        Assert.Equal(1u, player.Motives.Get(1)!.Exp);
        player.Motives.Load([player.Motives.Get(1)! with { Exp = 0 }]);
        var outcome = player.DecomposeMotives([1]);
        Assert.Equal(0, outcome.Code);
        Assert.NotEmpty(outcome.Recycle);
        Assert.Null(player.Motives.Get(1));
        Assert.All(outcome.Recycle, g => Assert.Equal(g.Count, player.Bag.CountOf(g.ItemId)));
        Assert.Equal(EnmItemReason.EnmItemChangeDecomposeMotives, outcome.Delivery.Reason);
        Assert.Single(player.DrainGameplayChanges().OfType<SCItemBagChangeNtf>());
        Assert.NotEqual(0, player.DecomposeMotives([1]).Code);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void MotiveLevelUp_PaysOverflowAndKeepsSpendAndRecycleSeparate()
    {
        var player = Fresh();
        var added = player.Motives.Add(player.Guid, 12031001, 0);
        Assert.True(added.Ok);
        var item = fixture.Rows("P_ItemTable").Select(r => r.GetProperty("id").GetUInt32())
            .First(id => player.Motives.ItemExpValue(id) > 0);
        player.Wallet.Credit(Assets.Motives.LevelCurrency, 10_000_000);
        player.Bag.Add(item, 1000);
        player.Bag.DrainChanged();

        var result = player.LevelUpMotive(added.UniqId, [new ItemGrant(item, 1000)], []);

        Assert.Equal(0, result.Code);
        Assert.NotEmpty(result.Recycle);
        Assert.All(result.Recycle, g => Assert.Equal(g.Count, player.Bag.CountOf(g.ItemId)));
        var bags = player.DrainGameplayChanges().OfType<SCItemBagChangeNtf>().ToArray();
        Assert.Equal(new[] { EnmItemReason.EnmItemChangeMotiveLevelUp, EnmItemReason.EnmItemChangeMotiveLevelUpRecycle }, bags.Select(b => b.Reason));
        Assert.Equal(0u, Assert.Single(bags[0].Items, i => i.ItemId == item).ItemNum);
    }

    [Fact]
    public void MonthCards_PayOnceAndNeverPayAfterExpiry()
    {
        var player = Fresh();
        var now = DateTimeOffset.FromUnixTimeSeconds(1700000000);
        player.MonthCards.Load([(2001u, now.AddDays(2).ToUnixTimeSeconds(), now.AddDays(-2).ToUnixTimeSeconds())]);
        var messages = player.SettleMonthCards(now);
        var reward = Assert.Single(Assert.Single(messages.OfType<SCMonthCardDailyRewardNtf>()).Rewards);
        Assert.Equal(90u, reward.Count);
        var moneyType = Assets.Items.MoneyTypeOf(reward.ItemId)!.Value;
        Assert.Equal(90, player.Wallet.Balance(moneyType));
        Assert.Single(player.DrainGameplayChanges().OfType<SCMoneyUpdate>());
        Assert.Empty(player.SettleMonthCards(now));
        Assert.Empty(player.DrainGameplayChanges());
        Assert.Empty(player.SettleMonthCards(now.AddDays(2)));
        Assert.Equal(90, player.Wallet.Balance(moneyType));
        Assert.Single(player.Mails.Entries, mail => mail.TemplateId == Assets.Charge.MonthCardOf(2001)!.ExpiredEmail);
    }

    [Fact]
    public void WorldSelectionAndExperience_HaveOneLevelNotificationOwner()
    {
        var player = Fresh();
        player.Progress.Load(20, 0, 0, 0, DateTimeOffset.UtcNow);
        player.CompleteRoleLogin();
        player.DrainGameplayChanges();
        Assert.Equal(0, player.SelectWorldLevel(1).Result);
        var selected = Assert.Single(player.DrainGameplayChanges().OfType<SCPlayerLevelDataNtf>());
        Assert.Equal(2u, selected.BeforeList.WorldLevelCur);
        Assert.Equal(1u, selected.UpdateList.WorldLevelCur);
        Assert.Equal(0, player.SelectWorldLevel(1).Result);
        Assert.Empty(player.DrainGameplayChanges());
        player.GrantTeamExp(10);
        player.SettleServerTargets();
        Assert.Single(player.DrainGameplayChanges().OfType<SCPlayerLevelDataNtf>());
    }

    [Fact]
    public void QuestGateWithoutExperience_IsCapturedByAggregateSettlement()
    {
        var player = Fresh();
        var open = false;
        player.Progress.QuestGate = _ => open;
        player.Progress.Load(20, 0, 0, 0, DateTimeOffset.UtcNow);
        player.CompleteRoleLogin();
        player.DrainGameplayChanges();
        open = true;
        player.SettleServerTargets();
        var changed = Assert.Single(player.DrainGameplayChanges().OfType<SCPlayerLevelDataNtf>());
        Assert.Equal(1u, changed.BeforeList.WorldLevelMax);
        Assert.Equal(2u, changed.UpdateList.WorldLevelMax);
        Assert.Equal(0u, changed.UpdateList.TeamExp);
        player.SettleServerTargets();
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void TaskCompletion_CapturesQuestGateAndKeepsProgressAfterReply()
    {
        var player = Fresh();
        player.InstallQuestGates();
        player.Progress.Load(20, 0, 0, 0, DateTimeOffset.UtcNow);
        player.Tasks.Load([(TaskAssets.QuestMain, 31039u, 3103912UL, Array.Empty<(ulong, uint, uint)>())], []);
        var before = player.LevelData();
        var result = player.ReportTaskAction(TaskAssets.QuestMain, 310391201, 1);
        Assert.Equal(0, result.Code);
        Assert.True(result.Outcome!.Progress.TaskCompleted);
        var changes = player.DrainGameplayChanges();
        var level = Assert.Single(changes.OfType<SCPlayerLevelDataNtf>());
        Assert.Equal(before, level.BeforeList);
        Assert.Equal(2u, level.UpdateList.WorldLevelMax);
        Assert.DoesNotContain(changes, m => m is SCTaskProgressUpdateNtf);
        Assert.DoesNotContain(result.Outcome.EffectNotifications, m => m is SCTaskProgressUpdateNtf);
        Assert.Contains(result.Outcome.Notifications, m => m is SCTaskProgressUpdateNtf);
        player.SettleServerTargets();
        Assert.Empty(player.DrainGameplayChanges().OfType<SCPlayerLevelDataNtf>());
    }

    [Fact]
    public void CharacterHealing_QueuesBothVitalsAndRoster_OnlyWhenChanged()
    {
        var player = Fresh();
        var id = player.Characters.All.First().InstId;
        player.Characters.SetHp(id, 1);
        player.HealRoster();
        var changes = player.DrainGameplayChanges();
        Assert.Single(changes.OfType<SCOutsideAttribNtf>());
        Assert.Single(changes.OfType<SCCharacterUpdateNtf>());
        player.HealRoster();
        Assert.Empty(player.DrainGameplayChanges());
    }

    private uint OpenGuide() => Assets.Guides.All.First(id => Assets.Guides.ConditionOf(id) == 0);

    [Fact]
    public void GuideRead_KeepsSeparateSnapshots_AndDoesNotReplay()
    {
        var player = Fresh();
        var guide = OpenGuide();
        Assert.False(player.Guides.IsRead(guide));
        var change = player.ReadGuides([guide]);
        Assert.Equal(0, change.Code);
        Assert.Equal([guide], change.Changed);
        var read = Assert.Single(player.Guides.InfosOf([guide]));
        Assert.Equal(EnmGuideState.Readed, read.State);
        player.DrainGameplayChanges();
        Assert.Empty(player.ReadGuides([guide]).Changed);
        Assert.Empty(player.DrainGameplayChanges());
    }

    [Fact]
    public void GuideRead_PaysTheBrowseReward_OnlyOnTheTransition()
    {
        var player = Fresh();
        var guide = Assets.Guides.All.First(id => Assets.Guides.ConditionOf(id) == 0 && Assets.Guides.BrowseRewardOf(id) != 0);
        var dropId = Assets.Guides.BrowseRewardOf(guide);
        Assert.NotEqual(expected: 0u, dropId);
        var reward = Assets.DropTable.Roll(dropId, new Random(1));
        Assert.NotEmpty(reward);

        var (code, changed, delivery) = player.ReadGuides([guide]);
        Assert.Equal(0, code);
        Assert.Equal([guide], changed);
        Assert.Equal(EnmItemReason.EnmItemChangeGuide, delivery.Reason);
        var coins = reward.Where(grant => Assets.Items.MoneyTypeOf(grant.ItemId) is not null).ToArray();
        var banked = reward.Where(grant => Assets.Items.TeamExpOf(grant.ItemId) is not null)
            .Aggregate(seed: 0UL, (sum, grant) => sum + (ulong)grant.Count * Assets.Items.TeamExpOf(grant.ItemId)!.Value);
        Assert.Equal(coins, delivery.Credited);
        Assert.Equal(banked, delivery.TeamExpFromItems);
        Assert.NotEmpty(delivery.Presentation);

        var replay = player.ReadGuides([guide]);
        Assert.Empty(replay.Changed);
        Assert.False(replay.Delivery.HasChanges);
    }

    [Fact]
    public void GuideLogin_OnlyRestoresReadPages()
    {
        var player = Fresh();
        var guide = OpenGuide();
        Assert.Single(player.ReadGuides([guide]).Changed);
        var restored = Fresh();
        restored.Guides.Load(player.Guides.Entries);
        Assert.Equal(guide, Assert.Single(restored.Guides.Entries).Key);
        restored.CompleteRoleLogin();
        Assert.Equal(guide, Assert.Single(restored.Guides.Entries).Key);
        Assert.Empty(restored.ReadGuides([guide]).Changed);
    }

    [Fact]
    public void EnterWanted_ResumesTheRunLeftOnTheSameEntry()
    {
        var player = Fresh();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        var relic = player.Assets.Wanted.AllRelics[0].Id;
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with { Relics = [relic] });

        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        Assert.Equal([relic], player.Wanted.CaptureRun()!.Relics);

        var other = player.Assets.Wanted.Entry(10102) is null ? 0u : 10102u;
        if (other != 0) Assert.Equal((int)EnmTextCode.EnmTextWantedIsInWanted, player.EnterWanted(other));
    }

    [Fact]
    public void WantedEliteEvent_AcceptsTheBattleOfItsWantedNpc()
    {
        var player = Fresh();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        var run = player.Wanted.CaptureRun()!;

        // Entry 10102, route 1013: step 5 (process 105) draws CBT1 event 24 (Elite), which has no NPC row; its level
        // object starts wanted NPC 5, battlefield 2060000004.
        var route = run with { EntryId = 10102, RouteId = 1013, MaxStep = 13 };
        player.Wanted.Load([], route with { Step = 5, Current = run.Current with {
            Status = EnmWantedStepStatus.EnmWssStart, ProcessId = 105, EventId = 24, EventDone = false, Awards = [] } });
        Assert.Equal(24u, player.Wanted.CaptureRun()!.Current.EventId);
        Assert.True(player.Wanted.MatchesBattle(2060000004));
        Assert.False(player.Wanted.MatchesBattle(123));

        // An event with its own battle NPC still requires that battlefield (step 2, process 102, event 51).
        player.Wanted.Load([], route with { Step = 2, Current = run.Current with {
            Status = EnmWantedStepStatus.EnmWssStart, ProcessId = 102, EventId = 51, EventDone = false, Awards = [] } });
        Assert.Equal(51u, player.Wanted.CaptureRun()!.Current.EventId);
        Assert.True(player.Wanted.MatchesBattle(2060103001));
        Assert.False(player.Wanted.MatchesBattle(2060000004));
    }

    [Fact]
    public void WantedBionics_CarryTheFightAttributesOfTheirSilverCreature()
    {
        var player = Fresh();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        var run = player.Wanted.CaptureRun()!;
        // Wanted creature 8100201: silver creature 81002 (Stinging Buzzer), quality 1.
        player.Wanted.Load([], run with { Bionics = [new Lunaria.Game.Wanted.WantedBionics(8100201, 7)] });
        var attr = player.Assets.Inside.Attr;

        // Crisis level 3: level 20 + (3 - 1) * 5 = 30, row 8100200130 (ATK 137, MAXHP 1000, crit 1500).
        // Flat stats go on the wire times 10000; permyriad rates as they are.
        var data = Assert.Single(player.Wanted.BionicsAttribData([]));
        Assert.Equal(7ul, data.InstId);
        Assert.Equal(137 * 10000, Assert.Single(data.AttribData, a => a.AttribType == attr.Atk).FinalValue());
        Assert.Equal(1000 * 10000, Assert.Single(data.AttribData, a => a.AttribType == attr.Maxhp).FinalValue());
        Assert.Equal(1500, Assert.Single(data.AttribData, a => a.AttribType == attr.AtkCriticalChance).FinalValue());

        // Crisis level 1: level 20, row 8100200120 (ATK 55).
        Assert.Equal(55 * 10000, Assert.Single(player.Wanted.BionicsAttribData([])[0].AttribData, a => a.AttribType == attr.Atk).FinalValue());
    }

    [Fact]
    public void WantedAward_QueuesOnlyAddedResources_AndRejectsReplay()
    {
        var player = Fresh();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        var oldBless = player.Assets.Wanted.AllBlesses[0].Id;
        var newBless = player.Assets.Wanted.AllBlesses[1].Id;
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with {
            Blesses = [oldBless],
            Current = run.Current with {
                EventDone = true, Status = EnmWantedStepStatus.EnmWssStart,
                Awards = [new Lunaria.Game.Wanted.WantedStepAward(1, 11, (uint)EWantedAwardType.AddBlessSelect, [newBless], false)]
            }
        });
        player.DrainGameplayChanges();
        var awards = player.Wanted.CaptureRun()!.Current.Awards.ToArray();
        Assert.NotEmpty(awards);

        foreach (var award in awards)
        {
            Assert.Equal(0, player.ChooseWantedAward(run.EntryId, award.AwardId, award.Uid, award.Options.First(), 0).Result);
            var expected = player.Wanted.ToResource();
            var changes = player.DrainGameplayChanges();
            Assert.Equal(new[] { newBless }, Assert.Single(changes.OfType<SCWantedBlessNtf>()).BlessIds);
            Assert.Equal(expected.Bonds, Assert.Single(changes.OfType<SCWantedBondNtf>()).Bonds);
            Assert.Empty(changes.OfType<SCWantedRelicsNtf>());
            Assert.Empty(changes.OfType<SCWantedBionicsNtf>());
            Assert.NotEqual(0, player.ChooseWantedAward(run.EntryId, award.AwardId, award.Uid, award.Options.First(), 0).Result);
            Assert.Empty(player.DrainGameplayChanges());
        }
    }

    [Fact]
    public void WantedAward_PartialChoiceSendsNoStepAndListsOnlyOpenAwards()
    {
        var player = Fresh();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        var bless = player.Assets.Wanted.AllBlesses[0].Id;
        var relic = player.Assets.Wanted.AllRelics[0].Id;
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with {
            Current = run.Current with {
                EventDone = true, Status = EnmWantedStepStatus.EnmWssStart,
                Awards = [
                    new Lunaria.Game.Wanted.WantedStepAward(1, 11, (uint)EWantedAwardType.AddBlessSelect, [bless], false),
                    new Lunaria.Game.Wanted.WantedStepAward(2, 12, (uint)EWantedAwardType.AddRelicSelect, [relic], false)
                ]
            }
        });

        var first = player.ChooseWantedAward(run.EntryId, 1, 11, bless, 0);
        Assert.Equal(0, first.Result);
        Assert.False(first.Finished);
        Assert.Null(first.Notification);
        Assert.Equal([2u], player.Wanted.ToStepNotification()!.StepData.AwardList.Select(a => a.Id));

        var last = player.ChooseWantedAward(run.EntryId, 2, 12, relic, 0);
        Assert.Equal(0, last.Result);
        Assert.True(last.Finished);
        Assert.NotNull(last.Notification);
    }

    [Fact]
    public void RewardPresentation_RemainsStableAcrossLaterGrants()
    {
        var player = Fresh();
        var first = player.GrantRewards([new ItemGrant(21206001, 1)], EnmItemReason.EnmItemChangeNormal);
        var second = player.GrantRewards([new ItemGrant(21206001, 2)], EnmItemReason.EnmItemChangeShopBuy);

        var firstPopup = Assert.Single(first.Presentation.OfType<SCAwardShowNtf>());
        var secondPopup = Assert.Single(second.Presentation.OfType<SCAwardShowNtf>());
        Assert.Equal(1u, Assert.Single(firstPopup.Items).ItemCount);
        Assert.Equal(2u, Assert.Single(secondPopup.Items).ItemCount);
        Assert.Equal(EnmItemReason.EnmItemChangeNormal, firstPopup.Source);
        Assert.Equal(EnmItemReason.EnmItemChangeShopBuy, secondPopup.Source);
        Assert.Equal(3u, player.Bag.CountOf(21206001));
        Assert.DoesNotContain(player.DrainGameplayChanges(), message => message is SCAwardShowNtf);
    }
}
