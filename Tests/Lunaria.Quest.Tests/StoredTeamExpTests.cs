using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class StoredTeamExpTests(QuestGameplayFixture fixture)
{
    private const uint CappedLevel = 20;
    private const uint WorldLevelTask = 31100;

    private uint Need(uint level) => fixture.Data.Progression.TeamExpToAdvance(level)!.Value;

    private Player AtTheCap(uint storedExp)
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.InstallQuestGates();
        player.TasksBootstrapped = true;
        while (player.Progress.TeamLevel < CappedLevel)
            player.GrantTeamExp(player.Progress.TeamExpToNextLevel()!.Value);
        player.GrantTeamExp(storedExp);
        player.DrainGameplayChanges();
        return player;
    }

    private static void FinishWorldLevelQuest(Player player) =>
        player.Tasks.Load([], [(TaskAssets.QuestMain, WorldLevelTask)]);

    [Fact]
    public void ExpEarnedAtTheCapIsStored()
    {
        var stored = Need(CappedLevel) + 120;
        var player = AtTheCap(stored);

        player.SettleServerTargets();

        Assert.Equal((CappedLevel, stored), (player.Progress.TeamLevel, player.Progress.TeamExp));
    }

    [Fact]
    public void RaisingTheCapAppliesEveryLevelTheStoredExpPaysFor()
    {
        var player = AtTheCap(Need(CappedLevel) + Need(CappedLevel + 1) + 120);
        FinishWorldLevelQuest(player);

        player.SettleServerTargets();

        Assert.Equal((CappedLevel + 2, 120u), (player.Progress.TeamLevel, player.Progress.TeamExp));
        Assert.Equal(2u, player.Progress.EarnedWorldLevel);

        player.SettleServerTargets();
        Assert.Equal((CappedLevel + 2, 120u), (player.Progress.TeamLevel, player.Progress.TeamExp));
    }

    [Fact]
    public void RaisingTheCapKeepsExpThatPaysForNoLevel()
    {
        var player = AtTheCap(Need(CappedLevel) - 1);
        FinishWorldLevelQuest(player);

        player.SettleServerTargets();

        Assert.Equal((CappedLevel, Need(CappedLevel) - 1), (player.Progress.TeamLevel, player.Progress.TeamExp));
    }

    [Fact]
    public void StoredExpWaitsForTheQuestGate()
    {
        var stored = Need(CappedLevel) + 120;
        var player = AtTheCap(stored);
        player.Progress.QuestGate = null;

        player.Progress.ApplyStoredTeamExp();

        Assert.Equal((CappedLevel, stored), (player.Progress.TeamLevel, player.Progress.TeamExp));
    }
}
