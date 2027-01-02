using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class RoleSessionTests
{
    [Fact]
    public void ShopPrice_MustNotWrapAnUnrepresentableBasketToFree()
    {
        var manager = new Lunaria.Game.Shop.ShopManager(_assets);
        var price = manager.PriceOf([
            new(1, 2147483648, new(1, 1, 1, 1, 1, uint.MaxValue, 0, 0, 0, 0, 0)),
            new(2, 2147483648, new(2, 1, 1, 1, 1, uint.MaxValue, 0, 0, 0, 0, 0)),
            new(3, 1, new(3, 1, 1, 1, 1, uint.MaxValue, 0, 0, 0, 0, 0)),
            new(4, 1, new(4, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0))
        ], false);
        Assert.True(Assert.Single(price.Currencies).Item2 > 0);
        Assert.True(price.ExceedsBalanceLimit);
    }

    [Fact]
    public async Task CreatureId_IsNeverReusedAfterReload()
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var manager = ctx.Player.SilverCreatures;
        var first = manager.TryCollect(29900001, ctx.Player.Guid, 1);
        Assert.NotNull(first);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        manager = ctx.Player.SilverCreatures;
        var next = manager.TryCollect(29900001, ctx.Player.Guid, 1);
        Assert.NotNull(next);
        Assert.True(next.UniqId > first.UniqId);
        Assert.Contains(first.UniqId, manager.Creatures.Keys);
        Assert.Equal(2, manager.Creatures.Count);
    }

    [Fact]
    public void CreatureIds_CrossThe32BitBoundaryWithoutLosingSources()
    {
        var manager = new SilverCreatureManager(_assets);
        var guid = new Lunaria.Common.GuidManager();
        var first = manager.TryCollect(29900001, guid, 1);
        Assert.NotNull(first);
        guid.Adopt(uint.MaxValue);
        var second = manager.TryCollect(29900001, guid, 1);
        Assert.NotNull(second);
        Assert.Equal(1ul + uint.MaxValue, second.UniqId);
        Assert.Equal(2, manager.Creatures.Count);
    }

    [Fact]
    public async Task SuspendedTrialTeam_KeepsDamageAcrossRunAndReconnect()
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var player = ctx.Player;
        EnterStoryTeam(player);
        var trial = player.CurrentTeamMembers()[0];
        player.SetTeamCharacterVitals(trial, hp: 1, liquid: 3);
        var before = player.CurrentTeamData();
        player.GlobalEvents.SetAtLeast(Lunaria.Game.Resources.GlobalEventSub.Task, ["41002"], 1);
        Assert.Equal(0, player.EnterWanted(10101));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.Equal(0, ctx.Player.LeaveWanted());
        Assert.Equal(before, ctx.Player.CurrentTeamData());
    }
}
