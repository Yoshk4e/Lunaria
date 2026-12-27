using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class SystemMailTests(QuestGameplayFixture fixture)
{
    private const string MailTask = "11002003";
    private const string RevelationTask = "11002054";

    private static readonly DateTimeOffset AfterEveryMail = new(2027, 1, 10, 0, 0, 0, TimeSpan.Zero);

    private IReadOnlyList<SystemMail> Configured => fixture.Data.SystemMails.All;

    [Fact]
    public void MailsWaitForTheSystemThatUnlocksThemAndKeepTheirOrder()
    {
        var player = new Player(1, fixture.Data);

        player.AdvanceTime(AfterEveryMail);
        Assert.Empty(player.Mails.Entries);

        Finish(player, MailTask);
        player.AdvanceTime(AfterEveryMail);
        Assert.Equal(Titles(Configured.TakeWhile(mail => mail.UnlockedBy == SystemFunction.MailUI)), Titles(player));

        Finish(player, RevelationTask);
        player.AdvanceTime(AfterEveryMail);
        Assert.Equal(Titles(Configured), Titles(player));
        Assert.Contains(Configured, mail => mail.UnlockedBy == SystemFunction.GachaUI);
    }

    [Fact]
    public void AMailArrivesOnceFromItsSendDateAndNotifiesTheClient()
    {
        var player = UnlockedPlayer();
        var first = Configured[0].SendAt;
        var due = Configured.Count(mail => mail.SendAt == first);

        player.AdvanceTime(first.AddSeconds(-1));
        Assert.Empty(player.Mails.Entries);
        player.DrainGameplayChanges();

        player.AdvanceTime(first);
        Assert.Equal(due, player.Mails.Count);
        Assert.Equal(due, player.DrainGameplayChanges().OfType<SCMailAddDelNft>().Sum(update => update.AddMails.Count));

        player.AdvanceTime(first.AddSeconds(1));
        Assert.Equal(due, player.Mails.Count);
    }

    [Fact]
    public void AMailShowsItsSendDateAndExpiresAfterItsDelivery()
    {
        var player = UnlockedPlayer();
        player.AdvanceTime(AfterEveryMail);

        foreach (var expected in Configured)
        {
            // Two surveys pay the same reward, so an entry can match more than one mail.
            var mail = player.Mails.Entries.First(mail =>
                mail.Contents[0].Title == expected.Mail.Title && mail.Items.SequenceEqual(expected.Rewards));
            Assert.Equal((uint)expected.SendAt.ToUnixTimeSeconds(), mail.Time);
            Assert.Equal((uint)AfterEveryMail.AddDays(expected.Mail.ExpirationDays).ToUnixTimeSeconds(), mail.ExpireTime);
            Assert.Equal((expected.Mail.Important, expected.Mail.From, expected.Mail.Content),
                (mail.Important, mail.Contents[0].From, mail.Contents[0].Content));
        }
    }

    [Fact]
    public async Task ReceivedMailsDoNotReturnAfterReconnect()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<GameDbContext>().UseSqlite(connection).Options;
        var factory = new PooledDbContextFactory<GameDbContext>(options);
        var repository = new RoleSaveRepository(factory, NullLogger<RoleSaveRepository>.Instance);
        await using (var db = await factory.CreateDbContextAsync())
        {
            await db.Database.EnsureCreatedAsync();
            db.Accounts.Add(new Account { Id = 1, AccountKey = "mail-test", Userid = "mail-test" });
            db.Roles.Add(new Role { Id = 1, AccountId = 1, Slot = 1 });
            await db.SaveChangesAsync();
        }
        var player = UnlockedPlayer();
        await repository.SaveAsync(1, player);
        player.AdvanceTime(AfterEveryMail);
        await repository.SaveAsync(1, player);

        var restored = new Player(1, fixture.Data);
        Assert.True(await repository.LoadIntoAsync(1, restored));
        Assert.Equal(player.ReceivedSystemMails, restored.ReceivedSystemMails);

        restored.AdvanceTime(AfterEveryMail.AddDays(365));
        Assert.Empty(restored.Mails.Entries);
    }

    [Theory]
    [InlineData("""[{ "id": "", "sendAt": "2026-12-11T19:00:00+08:00", "unlockedBy": "MailUI", "rewards": [], "mail": { "title": "T", "from": "F", "content": "C" } }]""")]
    [InlineData("""[{ "id": "a", "sendAt": "2026-12-11T19:00:00+08:00", "unlockedBy": "NotASystem", "rewards": [], "mail": { "title": "T", "from": "F", "content": "C" } }]""")]
    [InlineData("""[{ "id": "a", "sendAt": "2026-12-11T19:00:00+08:00", "unlockedBy": "MailUI", "rewards": [{ "itemId": 4294967295, "count": 1 }], "mail": { "title": "T", "from": "F", "content": "C" } }]""")]
    [InlineData("""[{ "id": "a", "sendAt": "2026-12-11T19:00:00+08:00", "unlockedBy": "MailUI", "rewards": [], "mail": { "title": "T", "from": "F" } }]""")]
    [InlineData("""[{ "id": "a", "sendAt": "2026-12-11T19:00:00+08:00", "unlockedBy": "MailUI", "rewards": [] }]""")]
    public void InvalidConfigurationIsRejected(string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            Assert.Throws<ResourceException>(() => new SystemMailAssets(path, fixture.Data.Items));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private Player UnlockedPlayer()
    {
        var player = new Player(1, fixture.Data);
        Finish(player, MailTask);
        Finish(player, RevelationTask);
        return player;
    }

    private static void Finish(Player player, string task) => player.GlobalEvents.SetAtLeast(GlobalEventSub.TaskStep, [task], 1);

    private static string[] Titles(IEnumerable<SystemMail> mails) => mails.Select(mail => mail.Mail.Title).ToArray();

    private static string[] Titles(Player player) => player.Mails.Entries.OrderBy(mail => mail.MailId).Select(mail => mail.Contents[0].Title).ToArray();
}
