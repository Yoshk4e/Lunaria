using Lunaria.Game.Player;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The Case Simulation screen reads the rewards selected for every entry when it opens.</summary>
[Collection("quest-gameplay")]
public sealed class WantedSavedSelectionTests(QuestGameplayFixture fixture)
{
    private const uint Entry = 10104;
    private const uint OtherEntry = 10105;

    [Fact]
    public void TheScreenReceivesTheSelectedRewardsOfEveryEntry()
    {
        var player = new Player(1, fixture.Data);
        Assert.Empty(player.Wanted.ToOutsideData(0).ChooseDrops);

        Assert.Equal(0, player.Wanted.SelectDrops(Entry, [2, 0]).Result);
        Assert.Equal(0, player.Wanted.SelectDrops(OtherEntry, [1, 3]).Result);

        Assert.Equal([
            new CmdWantedChooseDrop { EntryId = Entry, Indexes = { 0, 2 } },
            new CmdWantedChooseDrop { EntryId = OtherEntry, Indexes = { 1, 3 } }
        ], player.Wanted.ToOutsideData(0).ChooseDrops);
    }
}
