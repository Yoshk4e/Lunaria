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
public sealed class RedeemCodeTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void EveryCodePaysItsRewardsByMail()
    {
        Assert.NotEmpty(fixture.Data.RedeemCodes.All);
        foreach (var code in fixture.Data.RedeemCodes.All)
        {
            var player = new Player(1, fixture.Data);

            Assert.Equal(EnmTextCode.EnmTextOk, player.RedeemCode(code.Code));

            var mail = Assert.Single(player.Mails.Entries);
            Assert.Equal(code.Rewards, mail.Items);
            var update = Assert.Single(player.DrainGameplayChanges().OfType<SCMailAddDelNft>());
            Assert.Equal(mail.MailId, Assert.Single(update.AddMails).MailId);
        }
    }

    [Fact]
    public void ACodeUsesTheClientTemplateUnlessItHasItsOwnMail()
    {
        var player = new Player(1, fixture.Data);

        Assert.Equal(EnmTextCode.EnmTextOk, player.RedeemCode("SP777"));
        Assert.Equal((31100018u, (uint)EMailType.EnmMailTypeTemplate), player.Mails.Entries.Select(mail => (mail.TemplateId, mail.Type)).Single());

        Assert.Equal(EnmTextCode.EnmTextOk, player.RedeemCode("SILVERPALACE1214"));
        var letter = Assert.Single(player.Mails.Entries, mail => mail.Type == (uint)EMailType.EnmMailTypeSys);
        Assert.Equal(("Silver Studio", true, 0u), (letter.Contents[0].From, letter.Important, letter.ExpireTime));
    }

    [Fact]
    public void ACodeWorksOncePerCharacter()
    {
        var player = new Player(1, fixture.Data);

        Assert.Equal(EnmTextCode.EnmTextOk, player.RedeemCode(" silvergift "));
        Assert.Equal(EnmTextCode.EnmTextRedeemAlreadyDone, player.RedeemCode("SILVERGIFT"));
        Assert.Single(player.Mails.Entries);
        Assert.Equal(EnmTextCode.EnmTextOk, new Player(2, fixture.Data).RedeemCode("SILVERGIFT"));
    }

    [Fact]
    public void AReusableCodePaysEveryTime()
    {
        var original = fixture.Data.RedeemCodes;
        var property = typeof(GameData).GetProperty(nameof(GameData.RedeemCodes))!;
        property.SetValue(fixture.Data, Load("""[{ "code": "AGAIN", "rewards": [{ "itemId": 1, "count": 5 }], "reusable": true }]"""));
        try
        {
            var player = new Player(1, fixture.Data);

            Assert.Equal(EnmTextCode.EnmTextOk, player.RedeemCode("AGAIN"));
            Assert.Equal(EnmTextCode.EnmTextOk, player.RedeemCode("AGAIN"));
            Assert.Equal(2, player.Mails.Entries.Count);
        }
        finally
        {
            property.SetValue(fixture.Data, original);
        }
    }

    [Theory]
    [InlineData("", EnmTextCode.EnmTextRedeemError)]
    [InlineData("NOTACODE", EnmTextCode.EnmTextRedeemNotFound)]
    public void AnInvalidCodePaysNothing(string code, EnmTextCode expected)
    {
        var player = new Player(1, fixture.Data);

        Assert.Equal(expected, player.RedeemCode(code));
        Assert.Empty(player.Mails.Entries);
        Assert.Empty(player.RedeemedCodes);
    }

    [Fact]
    public async Task RedeemedCodesSurviveReconnect()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<GameDbContext>().UseSqlite(connection).Options;
        var factory = new PooledDbContextFactory<GameDbContext>(options);
        var repository = new RoleSaveRepository(factory, NullLogger<RoleSaveRepository>.Instance);
        await using (var db = await factory.CreateDbContextAsync())
        {
            await db.Database.EnsureCreatedAsync();
            db.Accounts.Add(new Account { Id = 1, AccountKey = "redeem-test", Userid = "redeem-test" });
            db.Roles.Add(new Role { Id = 1, AccountId = 1, Slot = 1 });
            await db.SaveChangesAsync();
        }
        var player = new Player(1, fixture.Data);
        await repository.SaveAsync(1, player);
        Assert.Equal(EnmTextCode.EnmTextOk, player.RedeemCode("SP777"));
        await repository.SaveAsync(1, player);

        var restored = new Player(1, fixture.Data);
        Assert.True(await repository.LoadIntoAsync(1, restored));

        Assert.Equal(EnmTextCode.EnmTextRedeemAlreadyDone, restored.RedeemCode("SP777"));
    }

    [Theory]
    [InlineData("""[{ "code": "A", "rewards": [] }]""")]
    [InlineData("""[{ "code": " ", "rewards": [{ "itemId": 1, "count": 1 }] }]""")]
    [InlineData("""[{ "code": "A", "rewards": [{ "itemId": 4294967295, "count": 1 }] }]""")]
    [InlineData("""[{ "code": "A", "rewards": [{ "itemId": 1, "count": 1 }] }, { "code": "a", "rewards": [{ "itemId": 1, "count": 1 }] }]""")]
    public void InvalidConfigurationIsRejected(string json)
    {
        Assert.Throws<ResourceException>(() => Load(json));
    }

    [Fact]
    public void ExpiryDateIsOptional()
    {
        var codes = Load("""
            [
              { "code": "A", "rewards": [{ "itemId": 1, "count": 1 }] },
              { "code": "B", "rewards": [{ "itemId": 1, "count": 1 }], "expiresAt": "2026-12-21T23:59:00+08:00" }
            ]
            """);

        Assert.Null(codes.Find("a")!.ExpiresAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 15, 59, 0, TimeSpan.Zero), codes.Find("b")!.ExpiresAt);
    }

    private RedeemCodeAssets Load(string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            return new RedeemCodeAssets(path, fixture.Data.Items);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
