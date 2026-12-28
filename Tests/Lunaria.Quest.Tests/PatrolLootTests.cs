using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class PatrolLootTests(QuestGameplayFixture fixture)
{
    private const uint WolfField = 109100401;
    private const uint WolfCluster = 11110310;
    private const uint CrudeClaw = 14020001;
    private const uint IntactClaw = 14030001;

    private (Player Player, Player.BattleLeaveOutcome Outcome) Fight(EBattleResultType result)
    {
        var player = new Player(1, fixture.Data);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        const EBattleType type = EBattleType.EnmBattleTypePatrol;
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = type, BattleFieldId = WolfField, BattlePlayId = WolfField }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = type, BattleFieldId = WolfField
        }));
        var outcome = player.LeaveBattle(new CSLeaveBattle {
            BattleUid = player.CurrentBattle!.Uid, BattleType = type, BattleFieldId = WolfField, BattleResult = result,
            BattlePlayId = WolfField, BattleInstId = WolfCluster, MonsterFromType = EnmMonsterFromType.EmonsterFromTable
        });
        return (player, outcome);
    }

    [Fact]
    public void WolfPatrolGivesItsClawsAndCoins()
    {
        var (player, outcome) = Fight(EBattleResultType.EnmBattleResultTypeSuccess);
        Assert.Equal(EnmItemReason.EnmItemChangeBattleEnd, outcome.BattleReward.Reason);
        Assert.Equal((5ul, 1ul), ((ulong)player.Bag.CountOf(CrudeClaw), (ulong)player.Bag.CountOf(IntactClaw)));
        var show = Assert.Single(outcome.BattleReward.Presentation.OfType<SCAwardShowNtf>());
        Assert.Equal([(1u, 120u), (CrudeClaw, 5u), (IntactClaw, 1u)],
            show.Items.Select(item => (item.ItemId, (uint)item.ItemCount)).OrderBy(pair => pair.ItemId));
    }

    [Fact]
    public void LostPatrolGivesNothing()
    {
        var (player, outcome) = Fight(EBattleResultType.EnmBattleResultTypeDeadFail);
        Assert.False(outcome.BattleReward.HasChanges);
        Assert.Equal(0ul, (ulong)player.Bag.CountOf(CrudeClaw));
    }

    // Families 3201xx to 3205xx: Metal-Blooded, maids, receivers, chains and power cores, one pack per world level.
    [Fact]
    public void EveryPatrolPackGivesTheItemsTheClientAnnounces()
    {
        for (var family = 1u; family <= 5; family++)
        for (var level = 1u; level <= 7; level++)
        {
            var grade = level < 3 ? 2 : level < 6 ? 3 : 4;
            var materials = Enumerable.Range(2, grade).Select(rarity => (uint)(14_000_000 + rarity * 10_000 + family));
            Assert.Equal(materials.Prepend(1u),
                fixture.Data.DropTable.Roll(320_000 + family * 100 + level, new Random(1)).Select(grant => grant.ItemId));
        }
    }

    [Fact]
    public void PackFollowsTheWorldLevel()
    {
        Assert.Equal(320101u, fixture.Data.BattleRewards.DropFor(WolfField, 1));
        Assert.Equal(320107u, fixture.Data.BattleRewards.DropFor(WolfField, 9));
    }
}
