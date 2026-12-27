using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>A tutorial dungeon has a training battle, which the client settles, and a practice battle in the same run.</summary>
[Collection("quest-gameplay")]
public sealed class TutorialDungeonFinishTests(QuestGameplayFixture fixture)
{
    private const EBattleType Type = EBattleType.EnmBattleTypeRepeatDungeon;
    private const uint Combat = 320000;
    private const uint Character = 301001;

    private Player InDungeon(uint dungeon)
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Dungeons.Enter(dungeon, 0, 1);
        return player;
    }

    private void Win(Player player, uint dungeon, int index)
    {
        var field = (uint)fixture.Data.Dungeons.Dungeon(dungeon)!.BattleId[index];
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = Type, BattleFieldId = field, BattlePlayId = dungeon }));
        var uid = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleUid = uid, BattleType = Type, BattleFieldId = field }));
        Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
            BattleUid = uid, BattleType = Type, BattleFieldId = field, BattlePlayId = dungeon,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
        }).Result);
    }

    private static (int Code, int Rewards) Finish(Player player, uint dungeon, bool victory, bool leave)
    {
        var (code, delivery, _) = player.FinishDungeon(dungeon, victory, leave, hordeKills: 0, replay: false);
        return (code, delivery is null ? 0 : delivery.Credited.Count + delivery.Stored.Count);
    }

    [Theory]
    [InlineData(Combat)]
    [InlineData(Character)]
    public void TrainingBattleFinishesTheTutorialAndThePracticeBattleFollows(uint dungeon)
    {
        var player = InDungeon(dungeon);
        Win(player, dungeon, 0);

        var (code, rewards) = Finish(player, dungeon, victory: true, leave: false);
        Assert.Equal(0, code);
        Assert.NotEqual(0, rewards);
        Assert.Equal(1u, player.Dungeons.Finishes[dungeon]);
        Assert.Equal((0, 0), Finish(player, dungeon, victory: true, leave: false));
        Assert.Equal(1u, player.Dungeons.Finishes[dungeon]);

        Win(player, dungeon, 1);
        Assert.Equal((0, 0), Finish(player, dungeon, victory: true, leave: true));
        Assert.Null(player.Dungeons.Current);
        Assert.Equal(1u, player.Dungeons.Finishes[dungeon]);
    }

    [Fact]
    public void FirstPassRewardIsGivenOnce()
    {
        var player = InDungeon(Combat);
        Win(player, Combat, 0);
        Assert.NotEqual(0, Finish(player, Combat, victory: true, leave: false).Rewards);
        Assert.Equal((0, 0), Finish(player, Combat, victory: true, leave: true));

        player.Dungeons.Enter(Combat, 0, 1);
        Win(player, Combat, 0);
        Assert.Equal((0, 0), Finish(player, Combat, victory: true, leave: false));
        Assert.Equal(2u, player.Dungeons.Finishes[Combat]);
    }

    [Fact]
    public void RetriedSettlementAfterReloadDoesNotCountAgain()
    {
        var player = InDungeon(Combat);
        Win(player, Combat, 0);
        Assert.NotEqual(0, Finish(player, Combat, victory: true, leave: false).Rewards);
        var save = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(save));

        Assert.Equal(player.Dungeons.Current!.PlayId, restored.Dungeons.Current!.PlayId);
        Assert.Equal((0, 0), Finish(restored, Combat, victory: true, leave: false));
        Assert.Equal(1u, restored.Dungeons.Finishes[Combat]);
    }

    [Fact]
    public void TutorialCannotFinishBeforeItsTrainingBattle()
    {
        var player = InDungeon(Combat);
        Assert.NotEqual(0, Finish(player, Combat, victory: true, leave: false).Code);
        Assert.Empty(player.Dungeons.Finishes);
    }
}
