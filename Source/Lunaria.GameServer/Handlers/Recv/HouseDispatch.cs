using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleHouseDispatch
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsDispatchCharacterToHouseReq)]
    public Task<SCDispatchCharacterToHouseRsp> Dispatch(NetContext ctx, CSDispatchCharacterToHouseReq req)
    {
        var (code, info) = ctx.Player.DispatchHouse(req.HouseId, req.CharUid);
        var reply = new SCDispatchCharacterToHouseRsp { Result = code, HouseSysInfo = ctx.Player.Houses.ToSystemInfo() };
        if (info is not null) reply.HouseInfo.Add(info);
        return Task.FromResult(reply);
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsBatchDispatchCharacterReq)]
    public Task<SCBatchDispatchCharacterRsp> Batch(NetContext ctx, CSBatchDispatchCharacterReq req)
    {
        if (req.DispatchList.Count > ctx.Assets.Houses.All.Count)
            return Task.FromResult(new SCBatchDispatchCharacterRsp { Result = (int)EnmTextCode.EnmTextWrongParam });

        var reply = new SCBatchDispatchCharacterRsp();
        var seen = new HashSet<uint>();

        foreach (var entry in req.DispatchList)
        {
            var (code, info) = seen.Add(entry.HouseId) ?
                ctx.Player.DispatchHouse(entry.HouseId, entry.CharUid) :
                ((int)EnmTextCode.EnmTextWrongParam, null);
            reply.DispatchResultList.Add(new BatchDispatchResultItem { HouseId = entry.HouseId, Result = code });
            if (info is not null) reply.HouseInfoList.Add(info);
        }
        reply.HouseSysInfo = ctx.Player.Houses.ToSystemInfo();
        return Task.FromResult(reply);
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsExitCharacterFromHouseReq)]
    public Task<SCExitCharacterFromHouseRsp> Exit(NetContext ctx, CSExitCharacterFromHouseReq req)
    {
        var (code, info) = ctx.Player.ExitHouseDispatch(req.HouseId);

        return Task.FromResult(new SCExitCharacterFromHouseRsp {
            Result = code, HouseInfo = info,
            HouseSysInfo = ctx.Player.Houses.ToSystemInfo()
        });
    }
}
