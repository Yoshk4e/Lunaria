using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CaseBoardLookupTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(20081051u, 2008206u)]
    [InlineData(20081062u, 2008210u)]
    public void StagePlacementsOverrideTheFallback(uint stage, uint expected)
    {
        Assert.Equal(expected, fixture.Data.Cases.NodeFor(2008207, stage));
    }

    [Theory]
    [InlineData(1002201ul, 1002201u)]
    [InlineData(ulong.MaxValue, 0u)]
    public void UnmatchedStagesUseTheClueFallback(ulong clue, uint expected)
    {
        Assert.Equal(expected, fixture.Data.Cases.NodeFor(clue, uint.MaxValue));
    }

    [Theory]
    [InlineData(200210510u, true)]
    [InlineData(1002101u, false)]
    [InlineData(uint.MaxValue, false)]
    public void BoardLocksUseServerStages(uint stage, bool locked)
    {
        Assert.Equal(locked, fixture.Data.Cases.BoardLocked(stage));
    }

    [Theory]
    [InlineData(1002u, 1002201u, true)]
    [InlineData(2008u, 2008210u, true)]
    [InlineData(1001u, 1002201u, false)]
    [InlineData(1002u, 0u, false)]
    [InlineData(uint.MaxValue, uint.MaxValue, false)]
    public void NodesBelongToTheirCase(uint caseId, uint node, bool valid)
    {
        Assert.Equal(valid, fixture.Data.Cases.HasNode(caseId, node));
    }

    [Theory]
    [InlineData(1001u, 1001100u, true)]
    [InlineData(1002u, 1002106u, true)]
    [InlineData(1001u, 1002106u, false)]
    [InlineData(1001u, 0u, false)]
    [InlineData(1001u, uint.MaxValue, false)]
    public void VideosBelongToTheirCase(uint caseId, uint video, bool valid)
    {
        Assert.Equal(valid, fixture.Data.Cases.HasVideo(caseId, video));
    }
}
