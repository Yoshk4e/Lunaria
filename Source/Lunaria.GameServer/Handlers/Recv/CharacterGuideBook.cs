using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterGuideBook
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsCharacterGuideBookReq)]
    public Task<SCCharacterGuideBookRsp> Query(NetContext ctx, CSCharacterGuideBookReq req) =>
        Task.FromResult(ctx.Player.CharacterGuideBook.Query());

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChangeGuidingCharacterReq)]
    public Task<SCChangeGuidingCharacterRsp> Select(NetContext ctx, CSChangeGuidingCharacterReq req) =>
        Task.FromResult(ctx.Player.CharacterGuideBook.Select(req.CharacterId));

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsChangeMaterialSwitchReq)]
    public Task<SCChangeMaterialSwitchRsp> MaterialSwitch(NetContext ctx, CSChangeMaterialSwitchReq req) =>
        Task.FromResult(ctx.Player.CharacterGuideBook.SetMaterialSwitch(req.MaterialSwitchState));
}
