using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class HuntFlowTests(QuestGameplayFixture fixture)
{
    private const uint Board = 1001;
    private const uint Hunt = 101304;
    private const uint ClueStage = 1013041;
    private const uint BossStage = 1013042;

    [Fact]
    public void UnconfiguredPosterCannotIssueABounty()
    {
        const uint unconfiguredPosterHunt = 101;
        var player = new Player(1, fixture.Data);
        var response = player.AcceptHunt(new CSHuntAcceptReq {
            HuntId = unconfiguredPosterHunt, AcceptType = EnmHuntAcceptType.Dialog
        });

        Assert.Equal((int)EnmTextCode.EnmTextHuntConfigNotFound, response.Result);
        Assert.Empty(player.Hunts.Save.Entries);
    }

    [Fact]
    public void NotebookAdvancesTheFinishedStage()
    {
        var player = AcceptBoardHunt();
        Assert.NotEqual(0, player.UnlockHuntStage(Hunt, ClueStage).Result);
        FinishTasks(player, ClueStage);

        var node = NodeUpdate(player);
        Assert.Equal(EnmHuntNodeStatus.Completed, node.Status);

        var reply = player.UnlockHuntStage(Hunt, ClueStage);
        Assert.Equal(0, reply.Result);
        Assert.Equal(BossStage, reply.Entry.StageId);
        Assert.Equal(reply, player.UnlockHuntStage(Hunt, ClueStage));
    }

    [Fact]
    public void BossRewardRequiresOneClaim()
    {
        var player = AcceptBoardHunt();
        FinishTasks(player, ClueStage);
        Assert.Equal(0, player.UnlockHuntStage(Hunt, ClueStage).Result);
        player.DrainGameplayChanges();

        var currency = (int)MoneyType.Coins;
        var balance = player.Wallet.Balance(currency);
        FinishTasks(player, ClueStage, BossStage);
        Assert.Equal(EnmHuntNodeStatus.Completed, NodeUpdate(player).Status);
        Assert.Equal(balance, player.Wallet.Balance(currency));
        Assert.Equal(EnmHuntStatus.Accepted, player.Hunts.Entry(Hunt)!.Status);

        var claim = player.UnlockHuntStage(Hunt, BossStage);
        Assert.Equal(0, claim.Result);
        Assert.Equal(EnmHuntStatus.Completed, claim.Entry.Status);
        Assert.Equal(0u, claim.Entry.StageId);
        var paid = player.Wallet.Balance(currency);
        Assert.True(paid > balance);
        Assert.Equal(claim, player.UnlockHuntStage(Hunt, BossStage));
        Assert.Equal(paid, player.Wallet.Balance(currency));
        Assert.Equal(1UL, player.Hunts.Completed(Hunt));
    }

    [Fact]
    public void OpenBoardRefillsAtTheSlotDeadline()
    {
        var player = AcceptBoardHunt();
        var slot = player.Hunts.Save.Boards.Single().Columns.Single(column => column.RefreshAt != 0);
        var deadline = DateTimeOffset.FromUnixTimeSeconds(slot.RefreshAt);

        Assert.Empty(player.AdvanceTime(deadline.AddSeconds(-1)).OfType<SCHuntBoardColumnUpdateNtf>());
        var update = Assert.Single(player.AdvanceTime(deadline).OfType<SCHuntBoardColumnUpdateNtf>());
        var replacement = Assert.Single(update.Columns, column => column.ColumnIndex == slot.Index);
        Assert.Equal(EnmHuntBoardColumnStatus.EnmHuntBoardColumnAvailable, replacement.Status);
        Assert.Equal(fixture.Data.Hunts.FirstReplacement, replacement.HuntId);
        Assert.Empty(player.AdvanceTime(deadline.AddSeconds(1)).OfType<SCHuntBoardColumnUpdateNtf>());
    }

    private Player AcceptBoardHunt()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", 0, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        var reply = player.AcceptHunt(new CSHuntAcceptReq { HuntId = Hunt, BoardId = Board, AcceptType = EnmHuntAcceptType.Board });
        Assert.Equal(0, reply.Result);
        player.DrainGameplayChanges();
        return player;
    }

    private void FinishTasks(Player player, params uint[] stages)
    {
        var finished = stages.SelectMany(id => fixture.Data.Hunts.Stage(id)!.NodeIdList)
            .Select(fixture.Data.Hunts.Node).Select(node => (node.TaskType, node.TaskId));
        player.Tasks.Load([], finished);
        player.HuntBookData();
    }

    private static HuntNode NodeUpdate(Player player) =>
        Assert.Single(Assert.Single(player.DrainGameplayChanges().OfType<SCHuntNodeUpdateNtf>()).Nodes);
}
