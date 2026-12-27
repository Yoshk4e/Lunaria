using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Tasks;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class QuestSavepointTests(QuestGameplayFixture fixture)
{
    private const ulong OpenWorld = 100001001001;
    private const ulong ChaseMap = 231001001001;
    private const uint Chase = 11012;
    private const ulong LastChaseStep = 11012005;
    private const ulong SetSavepoint = 1101200500;
    private const ulong ChaseExit = 13020005;

    private static readonly (int X, int Y, int Z) Entrance = (56657, 73336, 33914);

    private Player AtTheEndOfTheChase()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Tasks.Load([(TaskAssets.QuestMain, Chase, LastChaseStep, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.Map.Load(OpenWorld, 0, [], [], Entrance);
        Assert.True(player.Map.BeginEnter(ChaseMap, 0).Ok);
        Assert.Equal(0, player.Map.FinishEnter());
        return player;
    }

    [Fact]
    public void LeavingTheScriptedWorldLeadsToTheQuestSavepoint()
    {
        var player = AtTheEndOfTheChase();

        Assert.True(player.ReportTaskAction(TaskAssets.QuestMain, SetSavepoint, 1).Outcome!.Progress.Recorded);
        Assert.Contains(ChaseExit, player.Map.UnlockedSavepoints);

        Assert.True(player.Map.BeginEnter(OpenWorld, 0).Ok);
        Assert.Equal(OpenWorld, player.Map.MapId);
        Assert.Equal(fixture.Data.Maps.SavepointPos(ChaseExit), player.Map.Position);
        Assert.Equal(ChaseExit, player.Map.Savepoint);
        Assert.Equal(EnmBornPosType.EnmBornPosition, player.Map.BornPosType);
    }

    [Fact]
    public void LeavingWithoutAQuestSavepointLeadsBackToTheEntrance()
    {
        var player = AtTheEndOfTheChase();

        Assert.True(player.Map.BeginEnter(OpenWorld, 0).Ok);
        Assert.Equal(Entrance, player.Map.Position);
    }

    [Fact]
    public void OpenWorldQuestSavepointKeepsThePosition()
    {
        var player = new Player(1, fixture.Data);
        player.Map.Load(OpenWorld, 0, [], [], Entrance);

        Assert.Equal(0, player.Map.SetQuestSavepoint(ChaseExit));

        Assert.Equal(ChaseExit, player.Map.Savepoint);
        Assert.Equal(Entrance, player.Map.Position);
        Assert.Null(player.Map.ReturnPoint);
    }

    [Fact]
    public void EverySavepointTargetNamesASavepoint()
    {
        var targets = fixture.Data.Tasks.ServerTargetActions((int)ServerTarget.SetSavepoint).ToArray();

        Assert.Equal(5, targets.Length);
        Assert.All(targets, action => Assert.True(fixture.Data.Maps.SavepointExists(ulong.Parse(action.ServerParam2))));
    }
}
