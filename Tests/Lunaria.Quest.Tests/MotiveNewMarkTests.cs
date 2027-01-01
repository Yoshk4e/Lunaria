using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class MotiveNewMarkTests(QuestGameplayFixture fixture)
{
    private const uint Motive = 12031001;
    private const uint StandardMotives = 1002;

    private Player Fresh()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Tasks.Load([], [(1u, 11002u)]);
        return player;
    }

    private static (uint Id, bool IsNew)[] Marks(RewardDelivery delivery) => delivery.Presentation.OfType<SCPreciousAwardShowNtf>()
        .SelectMany(message => message.Items).Select(item => (item.ItemId, item.IsNew)).ToArray();

    [Fact]
    public void ARewardedMotiveIsNewOnlyOnce()
    {
        var player = Fresh();
        RewardDelivery Grant(uint count) => player.GrantRewards([new(Motive, count)], EnmItemReason.EnmItemChangeWantedExchange);

        Assert.Equal([(Motive, true), (Motive, false)], Marks(Grant(2)));

        var copies = player.Motives.All.Where(motive => motive.MotiveId == Motive).Select(motive => motive.UniqId).ToArray();
        Assert.Equal(0, player.DecomposeMotives(copies).Code);
        Assert.DoesNotContain(player.Motives.All, motive => motive.MotiveId == Motive);

        var again = Grant(1);
        Assert.Equal([(Motive, false)], Marks(again));
        Assert.False(Assert.Single(again.Presentation.OfType<SCAwardShowNtf>().Single().Items).IsNew);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADrawnMotiveIsNewOnlyIfNeverObtained(bool obtained)
    {
        var player = Fresh();
        var banner = fixture.Data.Gacha.Get(StandardMotives)!;
        player.GrantRewards([.. banner.Cost(multi: true, _ => ulong.MaxValue)!], EnmItemReason.EnmItemChangeGm);
        if (obtained) player.Profiles.RecordMotives([.. banner.FiveStarItems, .. banner.FourStarItems, .. banner.ThreeStarItems]);

        var (code, delivery) = player.DoGacha(StandardMotives, multi: true, player.UtcNow, new Random(1));

        Assert.Equal(0, code);
        var marks = Marks(delivery!.Rewards);
        Assert.Equal(10, marks.Length);
        Assert.Equal(obtained ? 0 : marks.Select(mark => mark.Id).Distinct().Count(), marks.Count(mark => mark.IsNew));
    }
}
