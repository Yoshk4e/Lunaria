using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The Stay Bonus chest of an elite room pays once.</summary>
[Collection("quest-gameplay")]
public sealed class WantedRedeemedChestTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10102;
    private const uint EliteStep = 5;
    private const uint EliteRoom = 1139;
    private const uint Chest = 1302;

    private Player InClearedEliteRoom()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();

        player.Wanted.Enter(Entry, player.Characters.All.Select(character => character.CharacterId).Take(1).ToArray());
        var run = player.Wanted.CaptureRun()!;
        player.Wanted.Load([], run with {
            Step = EliteStep,
            Current = run.Current with {
                ProcessId = fixture.Data.Wanted.StepsOf(run.RouteId, EliteStep).Single().Id, EventId = EliteRoom, EventDone = true
            }
        });
        player.DrainGameplayChanges();
        return player;
    }

    [Fact]
    public void ARedeemedChestLeavesTheRoom()
    {
        var player = InClearedEliteRoom();
        Assert.Contains(player.Wanted.Npcs(), npc => npc.Id == Chest);

        Assert.Equal(0, player.WantedStaminaExchange(Entry, 2).Result);

        var update = Assert.Single(player.DrainGameplayChanges().OfType<SCWantedNpcNtf>());
        Assert.Equal([Chest], update.RemoveIds);
        Assert.Empty(update.AddIds);
        Assert.DoesNotContain(player.Wanted.Npcs(), npc => npc.Id == Chest);
    }

    [Fact]
    public void ARefusedRedemptionKeepsTheChest()
    {
        var player = InClearedEliteRoom();

        Assert.NotEqual(0, player.WantedStaminaExchange(Entry, 1000).Result);

        Assert.Contains(player.Wanted.Npcs(), npc => npc.Id == Chest);
        Assert.Empty(player.DrainGameplayChanges().OfType<SCWantedNpcNtf>());
    }
}
