using Lunaria.GameServer.Net;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleAffinityData
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityEvent)]
    public Task<SCResAffinityEvent> Event(NetContext ctx, CSReqAffinityEvent req) => Task.FromResult(
        ctx.Player.TriggerAffinityEvent(req.EventType, req.CharUid, req.Count, req.Param));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityCoupleAction)]
    public Task<SCResAffinityCoupleAction> Couple(NetContext ctx, CSReqAffinityCoupleAction req) => Task.FromResult(
        ctx.Player.CompleteAffinityCoupleAction(req.CharUid, req.CoupleActionId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityAssistant)]
    public Task<SCResAffinityAssistant> Assistant(NetContext ctx, CSReqAffinityAssistant req) => Task.FromResult(
        ctx.Player.AssignAffinityAssistant(req.CharUid, req.AssistantPos));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityInfo)]
    public Task<SCResAffinityInfo> Query(NetContext ctx, CSReqAffinityInfo req) => Task.FromResult(ctx.Player.AffinityData());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityGift)]
    public Task<SCResAffinityGift> Gift(NetContext ctx, CSReqAffinityGift req) => Task.FromResult(
        ctx.Player.GiveAffinityGifts(req.CharUid, req.Items.Select(item => new ItemGrant(item.ItemId, item.Count)).ToArray(), req.IsInvite));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqAffinityReward)]
    public Task<SCResAffinityReward> Reward(NetContext ctx, CSReqAffinityReward req) =>
        Task.FromResult(ctx.Player.ClaimAffinityRewards(req.CharUid));
}
