using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Tasks;
using Msg;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class RoleSessionTests
{
    private void LoadTaskAction(Player player, ulong actionId)
    {
        var step = _assets.Tasks.StepOfAction(TaskAssets.QuestMain, actionId);
        var task = _assets.Tasks.TaskOfStep(TaskAssets.QuestMain, step);
        Assert.NotEqual(0u, task);
        player.Tasks.Load([(TaskAssets.QuestMain, task, step, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
    }

    [Fact]
    public async Task TaskGrant_AppliedMarkerAndRewardsSurviveRoleSwitchAndRewind()
    {
        const ulong action = 1100200100;
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        LoadTaskAction(ctx.Player, action);
        var books = ctx.Player.OwnedItemCount(11201003);
        var materials = ctx.Player.OwnedItemCount(11401001);
        var grant = ctx.Player.ReportTaskAction(TaskAssets.QuestMain, action, 1);
        Assert.True(grant.Outcome!.ActionDelivery.HasChanges);
        Assert.Equal(materials + 3, ctx.Player.OwnedItemCount(11401001));
        var held = ctx.Player.OwnedItemCount(11201003);
        Assert.Equal(books + 1, held);
        var effects = ctx.Player.Tasks.AppliedEffects.ToArray();
        LoadTaskAction(ctx.Player, action);
        ctx.Player.Tasks.LoadAppliedEffects(effects);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.False(ctx.Player.Tasks.HasAppliedEffect(TaskAssets.QuestMain, action));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.True(ctx.Player.Tasks.HasAppliedEffect(TaskAssets.QuestMain, action));
        var replay = ctx.Player.ReportTaskAction(TaskAssets.QuestMain, action, 1);
        Assert.True(replay.Outcome!.Progress.StepAdvanced);
        Assert.False(replay.Outcome.ActionDelivery.HasChanges);
        Assert.Equal(materials + 3, ctx.Player.OwnedItemCount(11401001));
        Assert.Equal(held, ctx.Player.OwnedItemCount(11201003));
    }

    [Fact]
    public async Task TaskCost_PendingClientReportSurvivesReloadAndRetriesOnlyOnce()
    {
        const ulong action = 310152000;
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        LoadTaskAction(ctx.Player, action);
        Assert.True(TargetParameter.TryItems(_assets.Tasks.Action(TaskAssets.QuestMain, action)!.ServerParam1, out var costs));
        Assert.All(costs, c => Assert.Equal(0u, ctx.Player.Bag.CountOf(c.ItemId)));
        Assert.False(ctx.Player.ReportTaskAction(TaskAssets.QuestMain, action, 1).Outcome!.Progress.Recorded);
        Assert.Contains((TaskAssets.QuestMain, action), ctx.Player.Tasks.ReportedTargets);
        Assert.True(ctx.Player.SaveDirty);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.DoesNotContain((TaskAssets.QuestMain, action), ctx.Player.Tasks.ReportedTargets);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.Contains((TaskAssets.QuestMain, action), ctx.Player.Tasks.ReportedTargets);
        foreach (var cost in costs) ctx.Player.Bag.Add(cost.ItemId, cost.Count * 2);
        Assert.Single(ctx.Player.SettleServerTargets(), o => o.Progress.SettledActions.Any(a => a.ActionId == action));
        Assert.All(costs, c => Assert.Equal(c.Count, ctx.Player.Bag.CountOf(c.ItemId)));
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var replay = ctx.Player.ReportTaskAction(TaskAssets.QuestMain, action, uint.MaxValue);
        Assert.False(replay.Outcome!.Progress.Recorded);
        Assert.All(costs, c => Assert.Equal(c.Count, ctx.Player.Bag.CountOf(c.ItemId)));
    }

    [Fact]
    public async Task TaskFailure_RollbackAndClearedReportsSurviveReload()
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        LoadTaskAction(ctx.Player, 3101703500);
        var failure = _assets.Tasks.Action(TaskAssets.QuestMain, 3101703550)!;
        var result = ctx.Player.ReportTaskAction(TaskAssets.QuestMain, failure.Id, 1);
        Assert.True(result.Outcome!.Progress.TaskFailed);
        Assert.Equal(31017031ul, result.Outcome.Progress.UpdatedData!.CurrentStep.StepId);
        Assert.Empty(result.Outcome.Progress.PassedSteps);
        Assert.False(result.Outcome.Delivery.HasChanges);
        Assert.Contains(result.Outcome.AllNotifications.OfType<SCTaskProgressUpdateNtf>(),
            n => n.UpdateType == EnmTaskActionUpdateType.EtaskActionUpdateTypeFail);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.Equal(31017031ul, ctx.Player.Tasks.TaskDataOf(TaskAssets.QuestMain, 31017)!.CurrentStep.StepId);
        Assert.Empty(ctx.Player.Tasks.ReportedTargets);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignIn_ClaimAndAttendanceSurviveSQLiteWithAndWithoutPriorClaim(bool priorClaim)
    {
        var ctx = Context();
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        var now = ctx.Player.UtcNow;
        var signIn = ctx.Player.SignIn;
        if (priorClaim)
        {
            signIn.Load(new([new(1001, 1, 1, 0)], 1, 0));
            Assert.NotEqual(0, signIn.Claim(1001).Response.Result);
        }
        signIn.Attend(id => id == 1001, now);
        var claim = signIn.Claim(1001);
        Assert.Equal(0, claim.Response.Result);
        Assert.Equal(priorClaim ? 2u : 1u, claim.Response.Day);
        var calendar = signIn.Data(1001);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 2));
        Assert.DoesNotContain(ctx.Player.SignIn.Data(1001).SigninDatas, day => day.HasClaimed);
        Assert.Equal(0, await _sessions.ActivateAsync(ctx, 1));
        Assert.Equal(calendar, ctx.Player.SignIn.Data(1001));
        Assert.NotEqual(0, ctx.Player.SignIn.Claim(1001).Response.Result);
        Assert.False(ctx.Player.SignIn.IsDirty);
    }
}
