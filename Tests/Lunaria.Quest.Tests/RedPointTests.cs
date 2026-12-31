using System.Text.Json;
using Lunaria.Game.Mail;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class RedPointTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void DungeonGroupsTheAgendaDoesNotListHaveNoNewMark()
    {
        var player = new Player(1, fixture.Data, new RedPointClock());
        player.Dungeons.IsConditionMet = _ => true;

        var marked = player.RedPointData().DynamicRedPointList
            .Where(row => row.RedPointId == (uint)ServerRedPoint.DungeonGroup).SelectMany(row => row.BussinessIds).ToArray();

        Assert.NotEmpty(marked);
        Assert.All(marked, id => Assert.NotEqual(0u, fixture.Data.Dungeons.Group((uint)id)!.UnlockCondition));
    }

    [Fact]
    public void OnlyTasksListedInTheQuestPanelRaiseTheNewTaskDot()
    {
        const uint listed = 70100, hidden = 80717, hunt = 1020101, openWorldEvent = 9002;
        var player = new Player(1, fixture.Data, new RedPointClock());
        Assert.NotNull(player.Tasks.StartTask(TaskAssets.QuestMain, listed));
        Assert.NotNull(player.Tasks.StartTask(TaskAssets.QuestMain, hidden));
        Assert.NotNull(player.Tasks.StartTask(TaskAssets.QuestMain, hunt));
        Assert.NotNull(player.Tasks.StartTask(TaskAssets.POIQuest, openWorldEvent));

        var dot = Assert.Single(player.RedPointData().DynamicRedPointList, row => row.RedPointId == (uint)ServerRedPoint.TaskNew);
        Assert.Equal(listed, Assert.Single(dot.BussinessIds));

        player.MarkRedPointsRead(new() {
            MarkDynamicReadList = { new DynamicRedPointData { RedPointId = (uint)ServerRedPoint.TaskNew, BussinessIds = { listed } } }
        });
        Assert.DoesNotContain(player.RedPointData().DynamicRedPointList, row => row.RedPointId == (uint)ServerRedPoint.TaskNew);
    }

    [Fact]
    public void NewMailAddsTheDotAndReadingTheLastUnreadLetterRemovesIt()
    {
        var clock = new RedPointClock();
        var player = new Player(1, fixture.Data, clock);
        var mailDot = (uint)ServerRedPoint.Mail;
        Assert.DoesNotContain(mailDot, player.RedPointData().StaticRedPointList);

        var first = SendMail(player);
        var second = SendMail(player);
        var add = Assert.Single(Updates(player));
        Assert.Equal(EnmRedPointChangeNotifyType.EnmRpCntAdd, add.NotifyType);
        Assert.Contains(mailDot, add.UpdatedStaticRedPointList);

        Assert.Equal(0, player.ReadMail(first));
        Assert.Empty(Updates(player));
        Assert.Equal(0, player.ReadMail(second));
        var remove = Assert.Single(Updates(player));
        Assert.Equal(EnmRedPointChangeNotifyType.EnmRpCntRemove, remove.NotifyType);
        Assert.Equal(mailDot, Assert.Single(remove.UpdatedStaticRedPointList));
        Assert.DoesNotContain(mailDot, player.RedPointData().StaticRedPointList);
    }

    [Fact]
    public void StaticAcknowledgementSurvivesSaveAndNewMailCanRaiseTheDotAgain()
    {
        var clock = new RedPointClock();
        var player = new Player(1, fixture.Data, clock);
        var mailDot = (uint)ServerRedPoint.Mail;
        var originalMail = SendMail(player);
        Assert.Contains(mailDot, player.RedPointData().StaticRedPointList);
        Assert.Equal(mailDot, Assert.Single(player.MarkRedPointsRead(
            new() { MarkStaticReadList = { mailDot } }).UpdatedStaticReadList));

        var saved = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var reloaded = new Player(1, fixture.Data, clock);
        RoleSaveMapper.Apply(reloaded, RoleSaveMigrations.Read(saved));
        reloaded.Mails.Load(player.Mails.Entries);
        Assert.False(reloaded.Mails.Get(originalMail)!.Open);
        Assert.DoesNotContain(mailDot, reloaded.RedPointData().StaticRedPointList);
        reloaded.Guid.Adopt(originalMail);
        var newMail = SendMail(reloaded);
        Assert.Contains(mailDot, Assert.Single(Updates(reloaded)).UpdatedStaticRedPointList);
        Assert.Equal(0, reloaded.ReadMail(newMail));
        Assert.Contains(mailDot, Assert.Single(Updates(reloaded)).UpdatedStaticRedPointList);
    }

    [Fact]
    public void FeatureUnlockUsesNativeBusinessIdsAndKeepsOtherUnreadFeatures()
    {
        var player = new Player(1, fixture.Data, new RedPointClock());
        var featureDot = (uint)ServerRedPoint.UnlockFeature;
        player.GlobalEvents.SetAtLeast(GlobalEventSub.Task, ["11005"], 1);
        Assert.Empty(Updates(player));

        var first = Assert.Single(player.RedPointData().DynamicRedPointList, row => row.RedPointId == featureDot);
        Assert.Equal(featureDot, first.RedPointId);
        Assert.Equal(40UL, Assert.Single(first.BussinessIds));

        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, ["1100304"], 1);
        var added = Assert.Single(Updates(player).SelectMany(update => update.UpdatedDynamicRedPointList),
            row => row.RedPointId == featureDot);
        Assert.Equal(featureDot, added.RedPointId);
        Assert.Equal(41UL, Assert.Single(added.BussinessIds));

        var reply = player.MarkRedPointsRead(new() {
            MarkDynamicReadList = { new DynamicRedPointData { RedPointId = featureDot, BussinessIds = { 40, 999 } } }
        });
        Assert.Equal(40UL, Assert.Single(Assert.Single(reply.UpdatedDynamicReadList).BussinessIds));
        Assert.Equal(41UL, Assert.Single(Assert.Single(player.RedPointData().DynamicRedPointList, row => row.RedPointId == featureDot).BussinessIds));
    }

    [Fact]
    public void WarrantAcknowledgementDoesNotHideTheNextDaysObjective()
    {
        var clock = new RedPointClock();
        var player = new Player(1, fixture.Data, clock);
        var warrantDot = (uint)ServerRedPoint.Warrant;
        Assert.DoesNotContain(warrantDot, player.RedPointData().StaticRedPointList);

        var progression = new ProgressionHooks();
        progression.Handle(player, new StaminaSpent(1), new PlayerChanges());
        Assert.Contains(warrantDot, Assert.Single(Updates(player)).UpdatedStaticRedPointList);
        player.MarkRedPointsRead(new() { MarkStaticReadList = { warrantDot } });
        Assert.DoesNotContain(warrantDot, player.RedPointData().StaticRedPointList);

        clock.Now = clock.Now.AddDays(1);
        progression.Handle(player, new StaminaSpent(1), new PlayerChanges());
        Assert.Contains(warrantDot, Assert.Single(Updates(player)).UpdatedStaticRedPointList);
    }

    [Fact]
    public void AgendaMarkStopsOnceTheDayIsFullAndReturnsTheNextDay()
    {
        const uint hotel = 5, login = 1, gift = 9;
        var clock = new RedPointClock();
        var player = new Player(1, fixture.Data, clock);
        Finish(player, login);
        Assert.False(AgendaMarked(player));
        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, ["11003222"], 1);
        Assert.True(AgendaMarked(player));

        player.ClaimDailyMissionPoints();
        player.ClaimDailyMissionRewards();
        Assert.False(AgendaMarked(player));

        Finish(player, hotel);
        Assert.True(AgendaMarked(player));
        Assert.Equal(100u, player.ClaimDailyMissionPoints().ActivePoint);
        Assert.True(AgendaMarked(player));
        player.ClaimDailyMissionRewards();
        Assert.False(AgendaMarked(player));

        Finish(player, gift);
        Assert.False(AgendaMarked(player));

        clock.Now = clock.Now.AddDays(1);
        Assert.False(AgendaMarked(player));
        Finish(player, login);
        Assert.True(AgendaMarked(player));
    }

    [Fact]
    public void AgendaMarkIgnoresUnreadTutorials()
    {
        var player = new Player(1, fixture.Data, new RedPointClock());
        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, ["11003222"], 1);
        Assert.True(player.IsSystemUnlocked((uint)SystemFunction.DailyActivity));
        Assert.Contains(fixture.Data.Guides.All, id => fixture.Data.Guides.BrowseRewardOf(id) != 0
            && player.Guides.CheckRead([id], player.IsGlobalConditionMet) == 0);
        Assert.False(AgendaMarked(player));
    }

    [Fact]
    public void ReadingANewBagItemClearsItsSavedFlagForGood()
    {
        const uint experienceBook = 11201003;
        var player = new Player(1, fixture.Data, new RedPointClock());
        var bagDot = (uint)ServerRedPoint.NewBagItem;
        Assert.DoesNotContain(player.RedPointData().DynamicRedPointList, row => row.RedPointId == bagDot);

        player.GrantRewards([new ItemGrant(experienceBook, 1)], EnmItemReason.EnmItemChangeNormal);
        var added = Assert.Single(Assert.Single(Updates(player)).UpdatedDynamicRedPointList);
        Assert.Equal(bagDot, added.RedPointId);
        Assert.Equal((ulong)experienceBook, Assert.Single(added.BussinessIds));

        player.MarkRedPointsRead(new() {
            MarkDynamicReadList = { new DynamicRedPointData { RedPointId = bagDot, BussinessIds = { experienceBook } } }
        });
        Assert.False(player.Bag.IsNew(experienceBook));
        Assert.DoesNotContain(player.RedPointData().DynamicRedPointList, row => row.RedPointId == bagDot);

        player.GrantRewards([new ItemGrant(experienceBook, 1)], EnmItemReason.EnmItemChangeNormal);
        Assert.False(player.Bag.IsNew(experienceBook));

        // Used up, saved and loaded: still not new.
        Assert.Equal(0, player.Bag.Remove(experienceBook, player.Bag.CountOf(experienceBook)));
        var saved = RoleSaveMapper.Capture(player);
        var restored = new Player(1, fixture.Data, new RedPointClock());
        restored.Bag.Load([], saved.ObtainedItems);
        restored.GrantRewards([new ItemGrant(experienceBook, 1)], EnmItemReason.EnmItemChangeNormal);
        Assert.False(restored.Bag.IsNew(experienceBook));
    }

    private static uint SendMail(Player player)
    {
        var (mail, _) = player.Mails.SendSystem(player.Guid, [], important: false, player.UtcNow.ToUnixTimeSeconds(),
            [new MailText("en", "Notice", "City Office", "Test message")]);
        return Assert.IsType<MailEntry>(mail).MailId;
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void HouseStockBadgeShowsOnLoginAnHourAfterTheLastClaim(int minutes, bool shown)
    {
        var clock = new RedPointClock();
        var player = PlayerWithIncome(clock);

        clock.Now += TimeSpan.FromMinutes(minutes);

        Assert.Equal(shown, player.RedPointData().StaticRedPointList.Contains((uint)ServerRedPoint.HouseStocks));
    }

    [Fact]
    public void HouseStockBadgeReturnsTwelveHoursAfterAClaimWhileOnline()
    {
        const uint stock = (uint)ServerRedPoint.HouseStocks;
        var clock = new RedPointClock();
        var player = PlayerWithIncome(clock);

        clock.Now += TimeSpan.FromHours(1);
        Assert.Contains(stock, player.RedPointData().StaticRedPointList);
        Assert.DoesNotContain(Updates(player), update => update.UpdatedStaticRedPointList.Contains(stock));
        Assert.Equal(0, player.ClaimHouseIncome().Code);
        Assert.Contains(Updates(player), update => update.NotifyType == EnmRedPointChangeNotifyType.EnmRpCntRemove
            && update.UpdatedStaticRedPointList.Contains(stock));

        clock.Now += TimeSpan.FromHours(12) - TimeSpan.FromSeconds(1);
        Assert.DoesNotContain(Updates(player), update => update.UpdatedStaticRedPointList.Contains(stock));
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Contains(Updates(player), update => update.NotifyType == EnmRedPointChangeNotifyType.EnmRpCntAdd
            && update.UpdatedStaticRedPointList.Contains(stock));
    }

    private Player PlayerWithIncome(RedPointClock clock)
    {
        var player = new Player(1, fixture.Data, clock);
        var time = clock.Now.ToUnixTimeSeconds();
        player.Houses.Load([new HouseState(fixture.Data.Houses.All.First().Id, EnmHouseState.Open, 1, time, 0) { IncomePerMinute = 60 }],
            player.Houses.System with { LastClaimTime = time });
        return player;
    }

    [Fact]
    public void IncomingFriendBadgeUsesTheSenderAndExpiresWithTheApplication()
    {
        const ulong sender = 12;
        var clock = new RedPointClock();
        var player = new Player(1, fixture.Data, clock);
        var friend = (uint)ServerRedPoint.FriendApplication;
        Assert.DoesNotContain(player.RedPointData().DynamicRedPointList, row => row.RedPointId == friend);

        player.SetFriendApplicationRedPoints([new FriendApplyData {
            ProfileData = new ProfileData { Uid = sender }, ExpireTime = (ulong)clock.Now.AddMinutes(1).ToUnixTimeSeconds()
        }]);
        Assert.Contains(Updates(player).SelectMany(update => update.UpdatedDynamicRedPointList),
            row => row.RedPointId == friend && row.BussinessIds.SequenceEqual([sender]));

        clock.Now = clock.Now.AddMinutes(1);
        Assert.Contains(Updates(player).Where(update => update.NotifyType == EnmRedPointChangeNotifyType.EnmRpCntRemove)
                .SelectMany(update => update.UpdatedDynamicRedPointList),
            row => row.RedPointId == friend && row.BussinessIds.SequenceEqual([sender]));
    }

    [Fact]
    public void DispatchBadgeAppearsAtCompletionAndClearsAfterClaim()
    {
        var clock = new RedPointClock();
        var player = new Player(1, fixture.Data, clock);
        player.GrantStarterState();
        var house = fixture.Data.Houses.All.First(row => fixture.Data.HouseDispatch.Get(row.Id)?.DispatchTime > 0);
        var rule = fixture.Data.HouseDispatch.Get(house.Id)!;
        var time = clock.Now.ToUnixTimeSeconds();
        player.Houses.Load([new HouseState(house.Id, EnmHouseState.Open, 1, time, 0) {
            DispatchTime = time, Characters = [player.Characters.All[0].InstId]
        }], player.Houses.System);
        var dispatch = (uint)ServerRedPoint.HouseDispatch;

        Assert.DoesNotContain(dispatch, player.RedPointData().StaticRedPointList);
        clock.Now += TimeSpan.FromSeconds(rule.DispatchTime);
        Assert.Contains(Updates(player), update => update.NotifyType == EnmRedPointChangeNotifyType.EnmRpCntAdd &&
            update.UpdatedStaticRedPointList.Contains(dispatch));
        Assert.Equal(0, player.ClaimHouseDispatch(house.Id).Code);
        Assert.Contains(Updates(player), update => update.NotifyType == EnmRedPointChangeNotifyType.EnmRpCntRemove &&
            update.UpdatedStaticRedPointList.Contains(dispatch));
    }

    [Fact]
    public void ShopRestockBadgeUsesTheCommodityIdAndStaysClearedAfterReading()
    {
        const uint commodity = 10200004;
        var clock = new RedPointClock();
        var player = new Player(1, fixture.Data, clock);
        var shop = (uint)ServerRedPoint.ShopGoodsRefreshed;
        player.Shop.Load([(commodity, 1, clock.Now)]);
        Assert.DoesNotContain(player.RedPointData().DynamicRedPointList, row => row.RedPointId == shop);

        clock.Now = GameDay.Start(clock.Now).AddDays(1);
        var added = Assert.Single(Updates(player).SelectMany(update => update.UpdatedDynamicRedPointList),
            row => row.RedPointId == shop);
        Assert.Equal((ulong)commodity, Assert.Single(added.BussinessIds));
        player.MarkRedPointsRead(new() {
            MarkDynamicReadList = { new DynamicRedPointData { RedPointId = shop, BussinessIds = { commodity } } }
        });
        Assert.DoesNotContain(player.RedPointData().DynamicRedPointList, row => row.RedPointId == shop);
    }

    private void Finish(Player player, uint mission)
    {
        var row = fixture.Data.DailyMissions.Mission(mission)!;
        player.DailyMissions.Record(row.SubType, row.Args, row.NeedCount);
    }

    private static bool AgendaMarked(Player player) =>
        player.RedPointData().StaticRedPointList.Contains((uint)ServerRedPoint.Agenda);

    private static SCRedPointUpdateNotify[] Updates(Player player) =>
        player.DrainGameplayChanges().OfType<SCRedPointUpdateNotify>().ToArray();

    private sealed class RedPointClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
