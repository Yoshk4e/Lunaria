using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>Some options of a random event start a battle. The client sends the option after the victory.</summary>
[Collection("quest-gameplay")]
public sealed class WantedAdventureBattleTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10104;
    private const uint Step = 7;
    private const uint Room = 1219;
    private const uint Adventure = 119;
    private const uint OptionBattle = 232008157;
    private const uint OtherOptionBattle = 232008158;

    private Player InAdventureRoom()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();

        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with {
            Step = Step,
            Current = run.Current with { ProcessId = fixture.Data.Wanted.StepsOf(run.RouteId, Step).Single().Id, EventId = Room }
        });
        return player;
    }

    private static void Resolve(Player player, uint content, uint dialog, bool completed)
    {
        var result = player.ResolveWantedAdventure(Adventure, content, dialog);
        Assert.Equal((0, completed), (result.Result, result.Completed));
    }

    [Fact]
    public void ABattleOptionOpensItsBattleAndThenEndsTheEvent()
    {
        var player = InAdventureRoom();
        Assert.False(player.Wanted.MatchesBattle(OptionBattle));

        Resolve(player, 11901, 1190101, completed: false);
        Resolve(player, 11902, 1191, completed: false);
        Assert.False(player.Wanted.MatchesBattle(OptionBattle));
        Resolve(player, 11903, 1190103, completed: false);

        Assert.True(player.Wanted.MatchesBattle(OptionBattle));
        Assert.False(player.Wanted.MatchesBattle(OtherOptionBattle));

        Assert.False(player.Wanted.OnBattleEnded(success: true).Completed);
        Resolve(player, 11905, 1193, completed: true);
        Assert.False(player.Wanted.MatchesBattle(OptionBattle));
        Assert.Contains(player.Wanted.Npcs(), npc => npc.EventTo != 0);
    }

    [Fact]
    public void EveryBattleOptionNamesABattleNpc() =>
        Assert.All(new uint[] { 1193, 1194, 20903, 20904 },
            id => Assert.Equal((uint)WantedNpcType.NormalBattle, fixture.Data.Wanted.Npc(fixture.Data.Wanted.AdventureOption(id)!.BattleNpcid)!.NpcType));
}
