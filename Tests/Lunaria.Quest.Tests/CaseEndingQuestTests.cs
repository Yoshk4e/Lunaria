using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Lunaria.Game.Tasks;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CaseEndingQuestTests(QuestGameplayFixture fixture)
{
    private const uint Main = TaskAssets.QuestMain;
    private const ulong City = 100001001001, Laboratory = 228001001001;
    private GameData Assets => fixture.Data;

    private Player After(uint caseId, ulong ending, uint quest, ulong step, ulong map, params uint[] finished)
    {
        var player = new Player(1, Assets);
        player.Tasks.Load([(Main, quest, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], finished.Select(id => (Main, id)));
        player.Map.Load(map, Assets.Starter.Savepoint, [], [], (0, 0, 0));
        Enter(player, map);
        player.Cases.Load([new CaseState { CaseId = caseId, Path = [(uint)ending], CompletedStages = [(uint)ending] }]);
        return player;
    }

    private static void Enter(Player player, ulong map)
    {
        Assert.Equal(0, player.Map.BeginEnter(map, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        player.SettleMapArrival(map);
    }

    private static ulong StepOf(Player player, uint task) => player.Tasks.TaskDataOf(Main, task)!.CurrentStep.StepId;

    /// <summary>Every published ending leads on, and no two endings share a quest.</summary>
    [Fact]
    public void EveryPublishedEndingStartsItsOwnQuest()
    {
        var endings = Assets.Cases.Stages.Where(stage => stage.StageAdvanceType == CaseStageAdvanceType.Publish).ToArray();
        Assert.Equal(35, endings.Length);

        var quests = endings.Select(stage => Assert.Single(Assets.Cases.QuestsAfter(stage.Id))).ToArray();
        Assert.Equal(quests.Length, quests.Distinct().Count());
    }

    [Theory]
    [InlineData(300111110, 70117, new uint[] { 70106 })]
    [InlineData(300111220, 70118, new uint[] { 70107, 70125 })]
    [InlineData(300111320, 70114, new uint[] { 70108, 70115, 70116 })]
    public void TheResearchSocietyEndingsPlayTheirSceneFirst(ulong ending, uint scene, uint[] following)
    {
        Assert.Equal([scene], Assets.Cases.QuestsAfter(ending));
        Assert.Equal(following, Assets.Tasks.NextTasks(Main, scene));
    }

    [Fact]
    public void PublishingAnEndingStartsItsQuest()
    {
        var player = After(2002, 20021062, 80301, 80301012, City);
        Assert.Equal(0, player.PublishCase(2002).Result);
        Assert.True(player.Tasks.IsProcessing(Main, 80398));

        player.SettleServerTargets();
        Assert.True(player.Tasks.IsFinished(Main, 80301));
        Assert.Equal(0, player.ReportTaskAction(Main, 8039800100, 1).Code);
        player.SettleServerTargets();
        Assert.Equal(80398002ul, StepOf(player, 80398));
    }

    /// <summary>A save that reached the ending before its quests were linked: the scene, the way out, then the city.</summary>
    [Fact]
    public void AFinishedDeductionResumesAtTheSceneAndNeverRestartsTheChapter()
    {
        var player = After(3001, 300111320, 70100, 70100062, Laboratory, 70113);
        player.ResumeCaseEndings();
        Assert.True(player.Tasks.IsProcessing(Main, 70114));
        Assert.False(player.Tasks.IsProcessing(Main, 70108));

        Assert.Equal(0, player.ReportTaskAction(Main, 7011400100, 1).Code);
        Assert.Equal(0, player.ReportTaskAction(Main, 7011400300, 1).Code);
        player.SettleServerTargets();
        Assert.Equal(70114007ul, StepOf(player, 70114));
        Assert.Equal(0, player.ReportTaskAction(Main, 7011400700, 1).Code);
        Enter(player, City);

        Assert.True(player.Tasks.IsFinished(Main, 70114));
        Assert.True(player.Tasks.IsFinished(Main, 70100));
        Assert.Equal(70108003ul, StepOf(player, 70108));
        Assert.True(player.Tasks.IsProcessing(Main, 70115));
        Assert.True(player.Tasks.IsProcessing(Main, 70116));
    }

    [Fact]
    public void ResumingDoesNotRepeatAFinishedEnding()
    {
        var player = After(3001, 300111320, 70108, 70108003, City, 70100, 70113, 70114, 70115, 70116);
        player.ResumeCaseEndings();
        Assert.Equal([70108u], player.Tasks.Processing.Values.Select(state => state.TaskId));

        var advanced = After(3001, 3001114, 70100, 70100062, Laboratory, 70108, 70114);
        advanced.ResumeCaseEndings();
        Assert.Equal([70100u], advanced.Tasks.Processing.Values.Select(state => state.TaskId));
    }

    /// <summary>The first step of an ending closes the case quest. It used to start it over.</summary>
    [Fact]
    public void ClosingAnUnfinishedCaseQuestPaysItOnceInsteadOfRestartingIt()
    {
        var player = After(3001, 300111320, 70100, 70100062, Laboratory, 70113, 70114);
        Assert.NotNull(player.Tasks.StartTask(Main, 70108));
        var results = player.SettleServerTargets();

        Assert.True(player.Tasks.IsFinished(Main, 70100));
        Assert.Single(results, result => result.Progress.TaskId == 70100 && result.Progress.TaskCompleted && result.Delivery.HasChanges);
        Assert.Equal(70108003ul, StepOf(player, 70108));
    }

    private static void Solve(Player player, params ulong[] clues)
    {
        foreach (var clue in clues) Assert.True(player.Cases.GiveClue(clue, DateTimeOffset.UnixEpoch));
        player.PutCaseClues([.. clues.Select(clue => new ClueStatus { ClueId = clue, NodeId = (uint)clue, OnSlot = true })]);
        player.DeduceCaseClues(clues);
    }

    /// <summary>The Old Tales: the first clue starts the tale, the next ones its hidden errands and the last ones its finale.</summary>
    [Theory]
    [InlineData(new ulong[] { 4001201, 4001202, 4001203, 4001204, 4001205 }, new ulong[] { 4001206, 4001207 }, 80215, new uint[] { 80209, 80210 }, 31117)]
    [InlineData(new ulong[] { 4002201, 4002202, 4002203, 4002204, 4002205 }, new ulong[] { 4002206, 4002207 }, 80114, new uint[] { 80107, 80108 }, 31116)]
    [InlineData(new ulong[] { 4003201, 4003202, 4003203, 4003204 }, new ulong[] { 4003205, 4003206, 4003207 }, 30305, new uint[0], 30310)]
    public void RegionCasesStartTheirQuestsStageByStage(ulong[] first, ulong[] second, uint tale, uint[] errands, uint finale)
    {
        var player = new Player(1, Assets);
        Solve(player, first[0]);
        Assert.Equal([tale], Started(player));

        Solve(player, first[1..]);
        Assert.Equal([.. errands.Append(tale).Order()], Started(player));

        Solve(player, second);
        Assert.Equal([.. errands.Append(tale).Append(finale).Order()], Started(player));
    }

    /// <summary>The clues of some tales can be found without the tale, so a save may be past its first stage.</summary>
    [Theory]
    [InlineData(4001, new uint[] { 4001101 }, new uint[] { 80215 })]
    [InlineData(4002, new uint[] { 4002101, 4002102 }, new uint[] { 80107, 80108, 80114 })]
    [InlineData(4003, new uint[] { 4003101, 4003102, 4003103 }, new uint[] { 30305 })]
    public void ASaveResumesTheQuestsOfEveryRegionStageItPassed(uint caseId, uint[] path, uint[] quests)
    {
        var player = new Player(1, Assets);
        player.Cases.Load([new CaseState { CaseId = caseId, Path = [.. path], CompletedStages = [.. path] }]);
        player.ResumeCaseEndings();
        Assert.Equal(quests, Started(player));

        player.Tasks.Load([], quests.Select(id => (Main, id)));
        player.ResumeCaseEndings();
        Assert.Empty(Started(player));
    }

    private static uint[] Started(Player player) => [.. player.Tasks.Processing.Values.Select(state => state.TaskId).Order()];
}
