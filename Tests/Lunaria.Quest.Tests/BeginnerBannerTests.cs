using System.Text.Json;
using Lunaria.Game.Gacha;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class BeginnerBannerTests(QuestGameplayFixture fixture)
{
    private const uint Beginner = 4001;
    private const uint Closed = (uint)EnmTextCode.EnmTextGachaNewbieClosed;

    [Theory]
    [InlineData(49, 0)]
    [InlineData(50, Closed)]
    public void TheBannerIsListedUntilItsLastPull(uint pulls, uint ret)
    {
        var player = PlayerAt(pulls);
        var save = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(save));

        Assert.Equal(ret, Listed(player));
        Assert.Equal(ret, Listed(restored));
    }

    [Fact]
    public void TheLastPullClosesTheBannerInItsOwnReply()
    {
        var player = PlayerAt(40);
        player.GrantRewards(
            [.. fixture.Data.Gacha.Get(Beginner)!.Cost(multi: true, _ => ulong.MaxValue)!], EnmItemReason.EnmItemChangeGm);

        var (code, delivery) = player.DoGacha(Beginner, multi: true, player.UtcNow, new Random(1));

        Assert.Equal(0, code);
        Assert.Equal(Closed, Assert.Single(delivery!.Pools).Ret);
        Assert.Equal((int)Closed, player.DoGacha(Beginner, multi: true, player.UtcNow, new Random(1)).Code);
    }

    private static uint Listed(Player player) =>
        player.GetPoolInfo([], player.UtcNow).PoolInfo.Single(pool => pool.PoolId == Beginner).Ret;

    private Player PlayerAt(uint pulls)
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.Load([], [(1u, 11002u)]);
        player.Gacha.Load(new GachaSave([new GachaPoolState(Beginner, pulls, 0, false, 0, 0)], [], true, true,
            new Dictionary<uint, uint>()));
        return player;
    }
}
