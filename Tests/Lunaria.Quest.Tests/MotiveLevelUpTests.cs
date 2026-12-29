using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class MotiveLevelUpTests(QuestGameplayFixture fixture)
{
    private const uint Motive = 12031001;
    private const uint GreenStone = 12220001;
    private const uint Stones = 60;

    private Player Fresh()
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Wallet.Credit(player.Wallet.CoinMoneyType, 1_000_000);
        return player;
    }

    [Fact]
    public void OneLineMayHoldMoreThanFiftyStones()
    {
        var player = Fresh();
        var target = player.Motives.Add(player.Guid, Motive, 1).UniqId;
        player.Bag.Add(GreenStone, Stones);
        Assert.True(Stones > fixture.Data.Motives.MaxCostCount);

        var result = player.LevelUpMotive(target, [new ItemGrant(GreenStone, Stones)], []);

        Assert.Equal(0, result.Code);
        Assert.True(player.Motives.Get(target)!.Level > 1);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, (int)EnmTextCode.EnmTextMotiveLevelupItemInvalid)]
    public void MaterialLinesStayLimited(int extra, int expected)
    {
        var player = Fresh();
        var target = player.Motives.Add(player.Guid, Motive, 1).UniqId;
        player.Bag.Add(GreenStone, 1);
        var feeds = Enumerable.Range(0, (int)fixture.Data.Motives.MaxCostCount - 1 + extra)
            .Select(_ => player.Motives.Add(player.Guid, Motive, 1).UniqId).ToArray();

        var result = player.LevelUpMotive(target, [new ItemGrant(GreenStone, 1)], feeds);

        Assert.Equal(expected, result.Code);
        Assert.All(feeds, feed => Assert.Equal(expected != 0, player.Motives.Owns(feed)));
    }

    // P_MotiveConstConfig RExp, SRExp and SSRExp in the 1.0.1 client, which previews the same amounts.
    [Theory]
    [InlineData(12031001, 1600)]
    [InlineData(12041001, 12000)]
    [InlineData(12051001, 30000)]
    public void AFedMotiveIsWorthTheAmountTheClientPreviews(uint motive, uint expected) =>
        Assert.Equal(expected, fixture.Data.Motives.RecycleExp(motive, fixture.Data.Motives.MinLevel));
}
