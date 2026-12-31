using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class TaskLookupTests(QuestGameplayFixture fixture)
{
    private const uint Prologue = 10001;
    private const ulong OpeningAction = 100010700;

    [Theory]
    [InlineData(TaskAssets.QuestMain, Prologue)]
    [InlineData(TaskAssets.POIQuest, 0u)]
    [InlineData(uint.MaxValue, 0u)]
    public void ActionOwnershipStaysInItsNamespace(uint type, uint expected)
    {
        Assert.Equal(expected, fixture.Data.Tasks.TaskOfAction(type, OpeningAction));
    }

    [Fact]
    public void UnknownActionsHaveNoOwner()
    {
        Assert.Equal(0u, fixture.Data.Tasks.TaskOfAction(TaskAssets.QuestMain, ulong.MaxValue));
    }

    [Fact]
    public void StepOrderUsesTheConfiguredGraph()
    {
        const ulong before = 10001390, after = 1000139;

        Assert.Equal(-1, fixture.Data.Tasks.CompareSteps(TaskAssets.QuestMain, Prologue, before, after));
        Assert.Equal(1, fixture.Data.Tasks.CompareSteps(TaskAssets.QuestMain, Prologue, after, before));
        Assert.Equal(0, fixture.Data.Tasks.CompareSteps(TaskAssets.QuestMain, Prologue, before, before));
    }

    [Fact]
    public void UnknownAndForeignStepsAreNotComparable()
    {
        const ulong step = 1000107;
        var other = fixture.Data.Tasks.FirstStep(TaskAssets.QuestMain, 11002);

        Assert.NotEqual(0ul, other);
        Assert.Null(fixture.Data.Tasks.CompareSteps(TaskAssets.QuestMain, Prologue, step, other));
        Assert.Null(fixture.Data.Tasks.CompareSteps(TaskAssets.QuestMain, Prologue, step, ulong.MaxValue));
        Assert.Null(fixture.Data.Tasks.CompareSteps(uint.MaxValue, Prologue, step, step));
    }
}
