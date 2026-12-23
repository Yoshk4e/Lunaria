using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleChargeDebtState
{
    // Local checkout is prepaid bind diamonds; it creates no external payment or refund debt.
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChargeDebtStateReq)]
    public Task<SCChargeDebtStateRsp> Data(NetContext ctx, CSChargeDebtStateReq req) =>
        Task.FromResult(new SCChargeDebtStateRsp { State = EnmChargeDebtState.Normal });
}
