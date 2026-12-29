using Lunaria.Game.Motives;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client switches to the new artwork by itself after the last ascension, so the server has to remember it.</summary>
[Collection("quest-gameplay")]
public sealed class MotiveBreakArtworkTests(QuestGameplayFixture fixture)
{
    private const ulong Uid = 900001;
    private const uint Motive = 12046004;
    private const uint Artwork = 120460040;

    private Player With(uint breakLevel)
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Motives.Load([new MotiveState { UniqId = Uid, MotiveId = Motive, Level = 80, RefineLevel = 1, BreakLevel = breakLevel }]);
        return player;
    }

    private Player Ascended()
    {
        var player = With(6);
        foreach (var cost in player.Motives.NextBreak(Uid)!.CostItems)
            player.Bag.Add(cost.ItemId, cost.Count);
        player.DrainGameplayChanges();
        Assert.Equal(0, player.BreakMotive(Uid).Code);
        return player;
    }

    private Player Reconnected(Player player)
    {
        var restored = With(7);
        RoleSaveMapper.Apply(restored, RoleSaveMapper.Capture(player));
        return restored;
    }

    private static uint Sent(Player player) => player.Motives.Query(1).MotiveElems.Single(motive => motive.MotiveUniqId == Uid).SkinId;

    [Fact]
    public void LastAscensionKeepsTheNewArtworkAfterReconnecting()
    {
        var player = Ascended();

        Assert.Equal(Artwork, Sent(player));
        Assert.Equal(Artwork, Sent(Reconnected(player)));
    }

    [Fact]
    public void ChoosingTheOriginalArtworkIsKeptToo()
    {
        var player = Ascended();

        Assert.Equal(0, player.ChangeMotiveSkin(Uid, 0).Result);

        Assert.Equal(0u, Sent(Reconnected(player)));
    }

    [Fact]
    public void EarlierAscensionsKeepTheOriginalArtwork()
    {
        Assert.Equal(0u, fixture.Data.Motives.BreakSkin(Motive, 6));
    }
}
