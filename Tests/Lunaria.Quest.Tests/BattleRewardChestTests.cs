using System.Text.Json;
using Lunaria.Game.Mail;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BattleRewardChestTests(QuestGameplayFixture fixture)
{
    private const uint Field = 100100201;
    private const ulong City = 100001001001;
    private const ulong Subregion = 100001001002;
    private const int RewardMoney = 17;

    private Player CreatePlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "partner", (int)EnmGender.Male, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }

    private (Player Player, OneCollectionData Chest) WinExposeBattle()
    {
        var player = CreatePlayer();
        player.GrantStarterState();
        player.Map.Load(City, 0, [], [], (152669, 38242, 32211));
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle {
            BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field, BattlePlayId = Field
        }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeExpose, BattleFieldId = Field
        }));

        var outcome = player.LeaveBattle(new CSLeaveBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = EBattleType.EnmBattleTypeExpose,
            BattleFieldId = Field, BattlePlayId = Field, BattleResult = EBattleResultType.EnmBattleResultTypeSuccess,
            BattleEndInfo = new BattleEndInfo {
                BlockId = Subregion, Vector3 = new Vector3Int { X = 152700, Y = 38300, Z = 32211 }
            }
        });

        Assert.Equal(0, outcome.Result);
        var chest = Assert.Single(Assert.Single(outcome.Notifications.OfType<SCCollectionDataNtf>()).NtfList);
        player.DrainGameplayChanges();
        return (player, chest);
    }

    [Fact]
    public void ExposedMonsterLeavesAChest()
    {
        var (player, chest) = WinExposeBattle();

        Assert.Equal(20688u, chest.CfgId);
        Assert.Equal(EnmCollectionFromType.EcollectFromBattle, chest.FromType);
        Assert.Equal(EnmCollectionStatus.EcsCanCollect, chest.Status);
        Assert.Equal((152700, 38300), (chest.Location.X, chest.Location.Y));
        Assert.Contains(chest, player.GetCollections([Subregion], skipDynamic: false, player.UtcNow));
        Assert.DoesNotContain(player.GetCollections([Subregion], skipDynamic: true, player.UtcNow), item => item.UniqId == chest.UniqId);
    }

    [Fact]
    public void OpeningTheChestCostsRiskAndPaysOnce()
    {
        var (player, chest) = WinExposeBattle();
        var risk = player.IntelRiskData().RiskValue;
        var before = player.Wallet.Balance(RewardMoney);

        var (code, outcome) = player.Collect(chest.UniqId, ENU_COLLECTION_OP.EnCollectionOpCollect, player.UtcNow);

        Assert.Equal(0, code);
        Assert.Equal(EnmCollectionFromType.EcollectFromBattle, outcome!.Item.FromType);
        Assert.Equal(EnmCollectionStatus.EcsDestroyed, outcome.Item.Status);
        Assert.Equal(risk - 10, player.IntelRiskData().RiskValue);
        Assert.Equal(10_000, player.Wallet.Balance(RewardMoney) - before);
        Assert.Contains(player.DrainGameplayChanges(), change => change is SCIntelRiskValueNtf);
        Assert.NotEqual(0, player.Collect(chest.UniqId, ENU_COLLECTION_OP.EnCollectionOpCollect, player.UtcNow).Code);
        player.AdvanceTime(player.UtcNow.AddSeconds(120));
        Assert.Empty(player.Mails.Entries);
    }

    [Fact]
    public void MissingRiskKeepsTheChest()
    {
        var (player, chest) = WinExposeBattle();
        player.IntelRisk.Spend((uint)player.IntelRiskData().RiskValue);

        Assert.Equal((int)EnmTextCode.EnmTextIntelRiskNotEnough,
            player.Collect(chest.UniqId, ENU_COLLECTION_OP.EnCollectionOpCollect, player.UtcNow).Code);
        Assert.NotNull(player.CollectionData(chest.UniqId));
        Assert.Equal(EnmCollectionStatus.EcsCanCollect, player.CollectionData(chest.UniqId)!.Status);
    }

    [Fact]
    public void ExpiredChestSendsRewardsOnce()
    {
        var (player, chest) = WinExposeBattle();
        var now = player.Collections.Get(chest.UniqId)!.StatusTime;
        var risk = player.IntelRiskData().RiskValue;
        var balance = player.Wallet.Balance(RewardMoney);
        var expires = now.AddSeconds(fixture.Data.Collections.Get(chest.CfgId)!.AutoCollectTime);

        player.AdvanceTime(expires.AddMilliseconds(-1));
        Assert.Empty(player.Mails.Entries);
        Assert.NotNull(player.CollectionData(chest.UniqId));

        player.AdvanceTime(expires);
        var mail = Assert.Single(player.Mails.Entries);
        var attachment = Assert.Single(mail.Items);
        Assert.Equal(21100008u, attachment.ItemId);
        Assert.Equal(10_000u, attachment.Count);
        Assert.Equal(balance, player.Wallet.Balance(RewardMoney));
        Assert.Equal(risk - 10, player.IntelRiskData().RiskValue);
        Assert.Null(player.CollectionData(chest.UniqId));
        Assert.Contains(player.DrainGameplayChanges().OfType<SCCollectionDataNtf>(),
            notification => notification.DeleteUid.Contains(chest.UniqId));
        Assert.NotEqual(0, player.Collect(chest.UniqId, ENU_COLLECTION_OP.EnCollectionOpCollect, expires).Code);

        player.AdvanceTime(expires.AddSeconds(1));
        Assert.Single(player.Mails.Entries);
        Assert.Equal(0, player.ReadMail(mail.MailId));
        Assert.Equal(0, player.ClaimMailAttachments(mail.MailId).Code);
        Assert.Equal(balance + 10_000, player.Wallet.Balance(RewardMoney));
        Assert.NotEqual(0, player.ClaimMailAttachments(mail.MailId).Code);
    }

    [Fact]
    public void ExpiredSavedChestIsMailedOnLogin()
    {
        var (player, chest) = WinExposeBattle();
        var section = RoleSaveMapper.Sections.Single(section => section.Name == "battle_chests");
        Assert.True(section.Changed(player));
        var saved = RoleSaveMigrations.Read(JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options));
        var restored = CreatePlayer();
        RoleSaveMapper.Apply(restored, saved);
        Assert.Equal(chest, restored.CollectionData(chest.UniqId));
        restored.Changes.AcceptAll();

        restored.InitializeRoleState(player.UtcNow.AddSeconds(120), hasSave: true);

        Assert.Null(restored.CollectionData(chest.UniqId));
        Assert.Single(restored.Mails.Entries);
        Assert.True(section.Changed(restored));
        Assert.Empty(RoleSaveMapper.Capture(restored).BattleChests);
    }

    [Fact]
    public void FullMailboxKeepsExpiredChestUntilDeliveryIsPossible()
    {
        var (player, chest) = WinExposeBattle();
        var now = player.UtcNow;
        var risk = player.IntelRiskData().RiskValue;
        for (var i = 0; i < player.Mails.BoxCap; i++)
            Assert.NotNull(player.Mails.SendSystem(player.Guid, [], important: true, now.ToUnixTimeSeconds(),
                [new MailText("en_US", "Test", "Test", "Test")], (uint)now.AddSeconds(121).ToUnixTimeSeconds()).Added);

        player.AdvanceTime(now.AddSeconds(120));
        Assert.NotNull(player.CollectionData(chest.UniqId));
        Assert.Equal(risk, player.IntelRiskData().RiskValue);

        player.AdvanceTime(now.AddSeconds(122));
        Assert.Null(player.CollectionData(chest.UniqId));
        Assert.Single(player.Mails.Entries);
    }

    [Fact]
    public void ExpiredChestMailIsNotSentAsAlreadyExpired()
    {
        var (player, chest) = WinExposeBattle();
        var now = player.UtcNow.AddSeconds(120);

        player.AdvanceTime(now);

        Assert.Null(player.CollectionData(chest.UniqId));
        var mail = Assert.Single(player.MailData(0, -1));
        Assert.True(mail.ExpireTime > now.ToUnixTimeSeconds());
    }

    [Fact]
    public void MailWithAnExpiryKeepsItOnTheWire()
    {
        var (player, _) = WinExposeBattle();
        var now = player.UtcNow;
        var expiry = (uint)now.AddDays(1).ToUnixTimeSeconds();
        var mail = player.Mails.SendSystem(player.Guid, [], important: false, now.ToUnixTimeSeconds(),
            [new MailText("en_US", "Test", "Test", "Test")], expiry).Added!;

        Assert.Equal(expiry, player.Mails.ToMailData(mail).ExpireTime);
    }
}
