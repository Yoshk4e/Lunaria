using Lunaria.Game.Characters;
using Xunit;

namespace Lunaria.Tests;

public sealed class TalentMasksTests
{
    [Fact]
    public void FreshMasks_NothingUnlocked()
    {
        var masks = new TalentState();
        Assert.False(masks.Node(0).Level > 0);
        Assert.False(masks.Node(127).Level > 0);
        Assert.False(masks.Node(128).Level > 0);
    }

    [Fact]
    public void Unlock_SetsOnlyThatNode()
    {
        var masks = new TalentState().WithNode(new(5, 1, 0)).WithNode(new(70, 1, 0));
        Assert.True(masks.Node(5).Level > 0);
        Assert.True(masks.Node(70).Level > 0);
        Assert.False(masks.Node(6).Level > 0);
        Assert.False(masks.Node(69).Level > 0);
    }
}
