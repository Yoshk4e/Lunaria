using Lunaria.Game.Player;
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
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Male, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.Tasks.Load([(1u, task, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);

        player.InitializeRoleState(DateTimeOffset.UtcNow, hasSave: true);

        Assert.Equal(expected, player.Tasks.TaskDataOf(1, task)!.CurrentStep.StepId);
    }
}
