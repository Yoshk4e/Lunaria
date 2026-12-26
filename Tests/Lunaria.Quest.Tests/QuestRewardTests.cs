using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class QuestRewardTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(10001u, 1000195ul, 211001001001ul, 30_000L, 2ul)]
    [InlineData(11001u, 1100121ul, 100001001001ul, 50_000L, 5ul)]
    public void CompletionPaysTheQuestDrop(uint task, ulong lastStep, ulong nextMap, long coins, ulong books)
    {
        const uint experienceBook = 11201003;
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        Assert.Equal(0, player.Map.BeginEnter(nextMap, 0).Code);
        Assert.Equal(0, player.Map.FinishEnter());
        player.Tasks.Load([(TaskAssets.QuestMain, task, lastStep, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        var coinsBefore = player.Wallet.Coin;
        var booksBefore = player.Bag.CountOf(experienceBook);

        player.SettleMapArrival(nextMap);

        Assert.True(player.Tasks.IsFinished(TaskAssets.QuestMain, task));
        Assert.Equal(coins, player.Wallet.Coin - coinsBefore);
        Assert.Equal(books, (ulong)(player.Bag.CountOf(experienceBook) - booksBefore));
    }
}
