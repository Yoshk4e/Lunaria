using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class QuestRewardTests(QuestGameplayFixture fixture)
{
    [Theory]
    [InlineData(10001u, 1000195ul, 211001001001ul, 40_000L, 5ul)]
    [InlineData(11001u, 1100121ul, 100001001001ul, 40_000L, 5ul)]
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

    [Theory]
    [InlineData("P_TasksList_QuestMain")]
    [InlineData("P_TasksList_POIQuest")]
    public void EveryQuestRewardResolves(string table)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.AssetsPath, "tables", table + ".json")));
        var rewards = json.RootElement.GetProperty(table).EnumerateObject()
            .Select(row => row.Value.TryGetProperty("rewardId", out var id) ? id.GetUInt32() : 0)
            .Where(id => id != 0).ToArray();

        Assert.NotEmpty(rewards);
        Assert.DoesNotContain(rewards, id => !fixture.Data.Drops.Exists(id) && !fixture.Data.DropTable.Exists(id));
    }

    [Fact]
    public void SystemPackPaysItsFixedContent()
    {
        var rewards = fixture.Data.DropTable.Roll(600014, new Random(1));

        Assert.Equal([
            new ItemGrant(770004, 400), new ItemGrant(770002, 50), new ItemGrant(1, 40_000),
            new ItemGrant(11201003, 5), new ItemGrant(12240001, 5)
        ], rewards);
    }
}
