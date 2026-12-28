using System.Text.Json;
using Lunaria.Game.Mail;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class MonthCardExpiryMailTests(QuestGameplayFixture fixture)
{
    private const uint Card = 2001;
    private const uint ThreeDayMail = 31100040;
    private const uint OneDayMail = 31100041;
    private const uint ExpiredMail = 31100042;
    private static readonly DateTimeOffset Expiry = new(2027, 1, 28, 4, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-73, 0u)]
    [InlineData(-72, ThreeDayMail)]
    [InlineData(-48, 0u)]
    [InlineData(-24, OneDayMail)]
    [InlineData(0, ExpiredMail)]
    [InlineData(24, ExpiredMail)]
    public void OnlyTheCurrentNoticeIsDelivered(int hoursFromExpiry, uint template)
    {
        var player = ActiveCard();
        var now = Expiry.AddHours(hoursFromExpiry);
        player.SettleMonthCards(now);

        if (template == 0)
            Assert.Empty(player.Mails.Entries);
        else
        {
            var mail = Assert.Single(player.Mails.Entries);
            Assert.Equal(template, mail.TemplateId);
            Assert.Equal((uint)now.AddDays(30).ToUnixTimeSeconds(), mail.ExpireTime);
            var update = Assert.Single(player.DrainGameplayChanges().OfType<SCMailAddDelNft>());
            Assert.Equal(template, Assert.Single(update.AddMails).TemplateId);
        }

        player.SettleMonthCards(now.AddSeconds(1));
        Assert.Equal(template == 0 ? 0 : 1, player.Mails.Count);
    }

    [Fact]
    public void DeletedNoticeStaysDeliveredAfterReload()
    {
        var player = ActiveCard();
        var reminder = Expiry.AddDays(-3);
        player.SettleMonthCards(reminder);
        var mail = Assert.Single(player.Mails.Entries);
        Assert.True(player.Mails.MarkRead(mail.MailId));
        Assert.Equal(0, player.Mails.Delete(mail.MailId));

        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(json));

        restored.SettleMonthCards(reminder.AddHours(1));
        Assert.Empty(restored.Mails.Entries);
        restored.SettleMonthCards(Expiry.AddDays(-1));
        Assert.Equal(OneDayMail, Assert.Single(restored.Mails.Entries).TemplateId);
    }

    [Fact]
    public void RenewalMovesTheNoticeWindow()
    {
        var player = ActiveCard();
        var reminder = Expiry.AddDays(-3);
        player.SettleMonthCards(reminder);
        Assert.Equal(ThreeDayMail, Assert.Single(player.Mails.Entries).TemplateId);

        Assert.Equal(0, player.MonthCards.Buy(Card, reminder).Result);
        player.SettleMonthCards(Expiry);
        Assert.Single(player.Mails.Entries);

        player.SettleMonthCards(player.MonthCards.Cards[Card].OverdueAt.AddDays(-3));
        Assert.Equal(new[] { ThreeDayMail, ThreeDayMail }, player.Mails.Entries.Select(mail => mail.TemplateId));
    }

    [Fact]
    public void FullMailboxRetriesTheDueNotice()
    {
        var player = ActiveCard();
        player.Mails.Load(Enumerable.Range(1, player.Mails.BoxCap).Select(id => new MailEntry { MailId = (uint)id }));
        player.SettleMonthCards(Expiry);
        Assert.DoesNotContain(player.Mails.Entries, mail => mail.TemplateId == ExpiredMail);

        Assert.True(player.Mails.MarkRead(1));
        player.SettleMonthCards(Expiry.AddSeconds(1));
        Assert.Single(player.Mails.Entries, mail => mail.TemplateId == ExpiredMail);
    }

    private Player ActiveCard()
    {
        var player = new Player(1, fixture.Data);
        player.MonthCards.Load([(Card, Expiry.ToUnixTimeSeconds(), Expiry.AddDays(-4).ToUnixTimeSeconds())]);
        return player;
    }
}
