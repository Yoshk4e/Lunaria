using Lunaria.Game.Player;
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

    private (Player Player, OneCollectionData Chest) WinExposeBattle()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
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
}
