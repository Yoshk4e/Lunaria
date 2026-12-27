using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class QuestResumeTests(QuestGameplayFixture fixture)
{
    [Theory]
    // The werewolf battle returns to the approach step, before the reveal that starts it.
    [InlineData(11001u, 1100119ul, 11001124ul)]
    // A save point keeps its own step.
    [InlineData(11001u, 11001124ul, 11001124ul)]
    // A step with a server target is a save point too.
    [InlineData(11001u, 1100106ul, 1100106ul)]
    // The previous save point is on another map.
    [InlineData(10001u, 1000113ul, 1000113ul)]
    public void LoginResumesFromTheLastSavePoint(uint task, ulong step, ulong expected)
    {
        var player = NewPlayer();
        player.Tasks.Load([(1u, task, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

        player.InitializeRoleState(DateTimeOffset.UtcNow, hasSave: true);

        Assert.Equal(expected, player.Tasks.TaskDataOf(1, task)!.CurrentStep.StepId);
    }

    [Theory]
    // The Bureau arena opens its walls while the role walks from the save point to the battle.
    [InlineData(207002001001ul, 91003u, 91003056ul, new[] { 9100305600ul, 9100305700ul, 9100303200ul },
        new[] { 9100301700ul, 9100301800ul, 9100301801ul }, 91003017ul, true)]
    // The open world keeps no such state, so the role stays where it logged out.
    [InlineData(100001001001ul, 11001u, 11001002ul, new[] { 1100100200ul, 1100112300ul, 1100112200ul },
        new[] { 1100112400ul, 1100111900ul }, 11001124ul, false)]
    public void LoginReturnsToWhereTheSavePointWasReached(
        ulong map, uint task, ulong start, ulong[] toSavePoint, ulong[] pastSavePoint, ulong savePoint, bool returns)
    {
        (int X, int Y, int Z) reached = (-14600, -13694, 759), battle = (-16294, -12824, 855);
        var player = NewPlayer();
        player.Map.Load(map, 0, [], [], reached);
        player.Tasks.Load([(1u, task, start, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.InitializeRoleState(DateTimeOffset.UtcNow, hasSave: true);
        Assert.Equal(0, player.Map.BeginEnter(0, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());

        foreach (var action in toSavePoint) Assert.Equal(0, player.Tasks.ReportAction(1, action, 1).Code);
        Assert.Equal(savePoint, player.Tasks.TaskDataOf(1, task)!.CurrentStep.StepId);
        Assert.True(player.Map.SyncPosition(battle));
        foreach (var action in pastSavePoint) Assert.Equal(0, player.Tasks.ReportAction(1, action, 1).Code);
        Assert.NotEqual(savePoint, player.Tasks.TaskDataOf(1, task)!.CurrentStep.StepId);

        var saved = JsonSerializer.Serialize(RoleSaveMapper.Capture(player));
        var restored = NewPlayer();
        RoleSaveMapper.Apply(restored, JsonSerializer.Deserialize<RoleSaveDocument>(saved)!);
        restored.InitializeRoleState(DateTimeOffset.UtcNow, hasSave: true);

        Assert.Equal(savePoint, restored.Tasks.TaskDataOf(1, task)!.CurrentStep.StepId);
        Assert.Equal(map, restored.Map.MapId);
        Assert.Equal(returns ? reached : battle, restored.Map.Position);
    }

    private Player NewPlayer()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Male, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        return player;
    }
}
