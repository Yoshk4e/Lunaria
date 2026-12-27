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

        var first = Assert.Single(player.RedPointData().DynamicRedPointList);
        Assert.Equal(featureDot, first.RedPointId);
        Assert.Equal(40UL, Assert.Single(first.BussinessIds));

        player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, ["1100304"], 1);
        var added = Assert.Single(Assert.Single(Updates(player)).UpdatedDynamicRedPointList);
        Assert.Equal(featureDot, added.RedPointId);
        Assert.Equal(41UL, Assert.Single(added.BussinessIds));

        var reply = player.MarkRedPointsRead(new() {
            MarkDynamicReadList = { new DynamicRedPointData { RedPointId = featureDot, BussinessIds = { 40, 999 } } }
        });
        Assert.Equal(40UL, Assert.Single(Assert.Single(reply.UpdatedDynamicReadList).BussinessIds));
        Assert.Equal(41UL, Assert.Single(Assert.Single(player.RedPointData().DynamicRedPointList).BussinessIds));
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
    public void ReadingANewBagItemClearsItsSavedFlagAndLaterAcquisitionRaisesItAgain()
    {
        const uint experienceBook = 11201003;
        var player = new Player(1, fixture.Data, new RedPointClock());
        var bagDot = (uint)ServerRedPoint.NewBagItem;
        Assert.Empty(player.RedPointData().DynamicRedPointList);

        player.GrantRewards([new ItemGrant(experienceBook, 1)], EnmItemReason.EnmItemChangeNormal);
        var added = Assert.Single(Assert.Single(Updates(player)).UpdatedDynamicRedPointList);
        Assert.Equal(bagDot, added.RedPointId);
        Assert.Equal((ulong)experienceBook, Assert.Single(added.BussinessIds));

        player.MarkRedPointsRead(new() {
            MarkDynamicReadList = { new DynamicRedPointData { RedPointId = bagDot, BussinessIds = { experienceBook } } }
        });
        Assert.False(player.Bag.IsNew(experienceBook));
        Assert.Empty(player.RedPointData().DynamicRedPointList);

        player.GrantRewards([new ItemGrant(experienceBook, 1)], EnmItemReason.EnmItemChangeNormal);
        Assert.Equal(bagDot, Assert.Single(Assert.Single(Updates(player)).UpdatedDynamicRedPointList).RedPointId);
    }

    private static uint SendMail(Player player)
    {
        var (mail, _) = player.Mails.SendSystem(player.Guid, [], important: false, player.UtcNow.ToUnixTimeSeconds(),
            [new MailText("en", "Notice", "City Office", "Test message")]);
        return Assert.IsType<MailEntry>(mail).MailId;
    }

    private static SCRedPointUpdateNotify[] Updates(Player player) =>
        player.DrainGameplayChanges().OfType<SCRedPointUpdateNotify>().ToArray();

    private sealed class RedPointClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
