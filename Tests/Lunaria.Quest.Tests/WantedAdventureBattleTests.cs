using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedAdventureBattleTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10102;
    private const uint Room = 1219;
    private const uint Adventure = 119;
    private const EBattleType Battle = EBattleType.EnmBattleTypeWanted;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdventureChoiceRequiresItsOwnBattleVictory(bool alternative)
    {
        var player = EnterAdventureRoom();
        var option = alternative ? 1194u : 1193u;
        var choiceContent = alternative ? 11906u : 11905u;
        var field = fixture.Data.Wanted.AdventureBattlefield(option);
        var otherField = fixture.Data.Wanted.AdventureBattlefield(alternative ? 1193u : 1194u);
        var poster = fixture.Data.Wanted.Entry(Entry)!.WantedPosterId;

        Assert.False(player.Wanted.MatchesBattle(field));
        Assert.Equal(0, player.ResolveWantedAdventure(Adventure, 11901, 1190101).Result);
        Assert.Equal(0, player.ResolveWantedAdventure(Adventure, 11902, alternative ? 1192u : 1191u).Result);
        Assert.Equal(0, player.ResolveWantedAdventure(Adventure, alternative ? 11904u : 11903u, alternative ? 1190105u : 1190103u).Result);

        Assert.NotEqual(0, player.EnterBattle(new CSEnterBattle { BattleType = Battle, BattleFieldId = otherField, BattlePlayId = poster }));
        Assert.NotEqual(0, player.ResolveWantedAdventure(Adventure, choiceContent, option).Result);
        FinishBattle(player, field, poster, EBattleResultType.EnmBattleResultTypeDeadFail);
        Assert.NotEqual(0, player.ResolveWantedAdventure(Adventure, choiceContent, option).Result);

        FinishBattle(player, field, poster, EBattleResultType.EnmBattleResultTypeSuccess);
        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(json));

        var completed = restored.ResolveWantedAdventure(Adventure, choiceContent, option);
        Assert.Equal(0, completed.Result);
        Assert.True(completed.Completed);
        Assert.False(restored.Wanted.MatchesBattle(field));
        Assert.NotEqual(0, restored.ResolveWantedAdventure(Adventure, choiceContent, option).Result);
    }

    [Theory]
    [InlineData(1193u)]
    [InlineData(1194u)]
    [InlineData(20903u)]
    [InlineData(20904u)]
    public void BattleOptionNamesABattleNpc(uint optionId)
    {
        var option = fixture.Data.Wanted.AdventureOption(optionId)!;
        Assert.Equal((uint)WantedNpcType.NormalBattle, fixture.Data.Wanted.Npc(option.BattleNpcId)!.NpcType);
    }

    private Player EnterAdventureRoom()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).ToArray());
        var run = player.Wanted.CaptureRun()!;
        const uint adventureStep = 3;
        var process = fixture.Data.Wanted.StepsOf(run.RouteId, adventureStep).Single();
        player.Wanted.Load([], run with {
            Step = adventureStep,
            Current = new WantedStepSnapshot(EnmWantedStepStatus.EnmWssStart, process.Id, Room, false, [])
        });
        var poster = fixture.Data.Wanted.Entry(Entry)!.WantedPosterId;
        player.Map.Load(fixture.Data.Wanted.Poster(poster)!.MapId, 0, [], [], (0, 0, 0));
        return player;
    }

    private static void FinishBattle(Player player, uint field, uint poster, EBattleResultType result)
    {
        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = Battle, BattleFieldId = field, BattlePlayId = poster }));
        var uid = player.CurrentBattle!.Uid;
        Assert.Equal(0, player.StartBattle(new CSStartBattle { BattleType = Battle, BattleFieldId = field, BattleUid = uid }));
        var outcome = player.LeaveBattle(new CSLeaveBattle {
            BattleType = Battle, BattleFieldId = field, BattlePlayId = poster, BattleUid = uid, BattleResult = result
        });
        Assert.Equal(0, outcome.Result);
        Assert.False(outcome.WantedStepCompleted);
    }
}
