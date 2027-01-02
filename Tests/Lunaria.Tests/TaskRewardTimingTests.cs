using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class TaskRewardTimingTests(BundledGameplayFixture fixture)
{
    [Theory]
    [InlineData(91001u)]
    [InlineData(31093u)]
    [InlineData(11006u)]
    public void PreviewOnlyTask_DoesNotCreditInventoryExperienceOrRewardPopup(uint task)
    {
        var player = new Player(1, fixture.Data);
        var assets = fixture.Data.Tasks;
        Assert.Equal(0u, assets.RewardDrop(1, task));
        var ui = fixture.Rows("C_TaskTaskUITable").Single(row => row.GetProperty("id").GetUInt32() == task);
        Assert.True(ui.GetProperty("uiRewardId").GetUInt32() > 0);
        var last = assets.Steps(1, task)[^1];
        player.Tasks.Load([(1u, task, last, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.Map.BeginEnter(100001001001, 0);
        player.Map.FinishEnter();
        var before = player.Progress.TeamExp;
        var inventory = player.InventoryItems().ToArray();
        var wallet = player.Wallet.All().ToArray();
        foreach (var id in assets.Actions(1, last))
        {
            var result = player.ReportTaskAction(1, id, 1);
            Assert.Equal(0, result.Code);
            Assert.False(result.Outcome!.Delivery.HasChanges);
            Assert.DoesNotContain(result.Outcome.AllNotifications, n => n is SCPreciousAwardShowNtf);
        }
        Assert.True(player.Tasks.IsFinished(1, task));
        Assert.Equal(before, player.Progress.TeamExp);
        Assert.Equal(inventory, player.InventoryItems());
        Assert.Equal(wallet, player.Wallet.All());
    }

    [Fact]
    public void MainQuest_PaysConfiguredRewardOnceAtCompletion()
    {
        var player = new Player(1, fixture.Data);
        player.Tasks.Load([(1u, 11002u, 11002061ul, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        Assert.Equal(600002u, fixture.Data.Tasks.RewardDrop(1, 11002));
        Assert.Empty(player.SettleServerTargets());
        player.RecordTaskEvent(Lunaria.Game.Tasks.ServerTarget.BuyItem, 11041004);
        var outcome = Assert.Single(player.SettleServerTargets(), o => o.Progress.TaskId == 11002 && o.Progress.TaskCompleted);
        Assert.True(outcome.Delivery.HasChanges);
        Assert.Equal(EnmItemReason.EnmItemChangeTask, outcome.Delivery.Reason);
        Assert.Equal(5u, player.Bag.CountOf(11201003));
        Assert.Equal(40000ul, player.OwnedItemCount(1));
        Assert.True(outcome.Delivery.TeamExpAwarded >= 800);
        Assert.Empty(player.ReportTaskAction(1, 1100206101, 1).Outcome!.AllNotifications);
        player.RecordTaskEvent(Lunaria.Game.Tasks.ServerTarget.BuyItem, 11041004);
        Assert.Empty(player.SettleServerTargets());
        Assert.Equal(5u, player.Bag.CountOf(11201003));
        Assert.Equal(40000ul, player.OwnedItemCount(1));
    }
}
