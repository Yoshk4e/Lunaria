using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using System.Text.Json;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WorldDungeonBattleTests(QuestGameplayFixture fixture)
{
    private const uint Dungeon = 201011;
    private const uint Battle = 11411101;
    private const uint Field = 100103001;
    private const uint Reward = 332101;
    private const uint WolfField = 109100401;

    private Player InDungeon(uint dungeon = Dungeon, uint reward = Reward)
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Dungeons.Enter(dungeon, reward, 1);
        return player;
    }

    private static int Enter(Player player, EBattleType type, uint field) =>
        player.EnterBattle(new CSEnterBattle { BattleType = type, BattleFieldId = field, BattlePlayId = Battle });

    [Fact]
    public void WonBattleCompletesTheDungeonAndLeavesItsReward()
    {
        const EBattleType type = EBattleType.EnmBattleTypeWorldDungeon;
        var player = InDungeon();

        Assert.Equal(0, Enter(player, type, Field));
        var uid = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleUid = uid, BattleType = type, BattleFieldId = Field }));
        Assert.Equal(0, player.LeaveBattle(new CSLeaveBattle {
            BattleUid = uid, BattleType = type, BattleFieldId = Field, BattlePlayId = Battle,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess
        }).Result);

        Assert.Equal(0, player.FinishDungeon(Dungeon, victory: true, leave: false, hordeKills: 0, replay: false).Code);
        Assert.Null(player.Dungeons.Current);
        var pending = Assert.Single(player.Dungeons.PendingRewards);
        Assert.Equal((Dungeon, Reward), ((uint)pending.DungeonId, pending.SelectDropId));
        Assert.Equal(0, Enter(player, EBattleType.EnmBattleTypePatrol, WolfField));
    }

    [Theory]
    [InlineData(EBattleType.EnmBattleTypeWorldDungeon, WolfField)]
    [InlineData(EBattleType.EnmBattleTypePatrol, WolfField)]
    [InlineData(EBattleType.EnmBattleTypePatrol, Field)]
    public void OtherBattlesStayRefusedDuringTheDungeon(EBattleType type, uint field) =>
        Assert.NotEqual(0, Enter(InDungeon(), type, field));

    [Fact]
    public void WorldFightWithoutADungeonIsAccepted()
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        Assert.Equal(0, Enter(player, EBattleType.EnmBattleTypeWorldDungeon, Field));
    }

    [Fact]
    public void RunLeftInTheOpenWorldEndsAtLogin()
    {
        var restored = Restore(InDungeon());
        Assert.Null(restored.Dungeons.Current);
        Assert.Equal(0, Enter(restored, EBattleType.EnmBattleTypePatrol, WolfField));
    }

    [Fact]
    public void RunOnItsOwnMapIsKeptAtLogin()
    {
        var row = fixture.Data.Dungeons.Dungeons.First(row => fixture.Data.Dungeons.KindOf(row.Id) == DungeonKind.Week);
        var weekly = checked((uint)row.Id);
        Assert.Equal(weekly, Restore(InDungeon(weekly, checked((uint)row.RewardDrop[0]))).Dungeons.Current!.DungeonId);
    }

    private Player Restore(Player player)
    {
        // The saved selection is checked at login, and these runs skip the reward choice of the entry screen.
        var saved = RoleSaveMapper.Capture(player);
        saved = saved with { Dungeons = saved.Dungeons! with { Selections = [] } };
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(JsonSerializer.Serialize(saved, SaveJson.Options)));
        return restored;
    }
}
