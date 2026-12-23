using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleWantedGems
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedGemsReq)]
    public async Task<SCWantedGemsRsp> Inventory(NetContext ctx, CSWantedGemsReq req)
    {
        if (!ctx.Player.Wanted.IsRunning)
            return new SCWantedGemsRsp { Result = (int)EnmTextCode.EnmTextWantedNotInWanted };

        await ctx.NotifyAsync(new SCWantedGemsNtf { Gems = { ctx.Player.Wanted.Gems } }).ConfigureAwait(false);
        await ctx.NotifyAsync(new SCWantedGemEvolveNtf { EvolveList = { ctx.Player.Wanted.GemEvolutions() } }).ConfigureAwait(false);
        await ctx.NotifyAsync(new SCWantedGemMergeNtf { MergeList = { ctx.Player.Wanted.GemMerges() } }).ConfigureAwait(false);
        return new SCWantedGemsRsp { Result = 0, Gems = { ctx.Player.Wanted.Gems } };
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedGemAutoEquipReq)]
    public Task<SCWantedGemAutoEquipRsp> AutoEquip(NetContext ctx, CSWantedGemAutoEquipReq req) => Task.FromResult(
        ctx.Player.SetWantedGemAutoEquip(req.WantedId, req.Off));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedGemEvolveReq)]
    public Task<SCWantedGemEvolveRsp> Evolve(NetContext ctx, CSWantedGemEvolveReq req) => Task.FromResult(
        ctx.Player.EvolveWantedGem(req.EvolveInfo));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedGemMergeReq)]
    public Task<SCWantedGemMergeRsp> Merge(NetContext ctx, CSWantedGemMergeReq req) => Task.FromResult(
        ctx.Player.MergeWantedGem(req.MergeInfo));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsWantedGemChainReq)]
    public Task<SCWantedGemChainRsp> Chain(NetContext ctx, CSWantedGemChainReq req) => Task.FromResult(
        new SCWantedGemChainRsp { Result = 0, GemChain = ctx.Player.Assets.WantedGems.Chain() });
}
