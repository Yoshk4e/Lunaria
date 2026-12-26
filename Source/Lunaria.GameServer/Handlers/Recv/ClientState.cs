using Google.Protobuf;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleClientState
{
    // The client reports its idle state as soon as the connection is bound, before role login.
    [RequireLogin(LoginRequirement.Account)]
    [GameHandler(EClientServerCmds.CsIdleStateReportReq)]
    public Task<SCIdleStateReportRsp> Idle(NetContext ctx, CSIdleStateReportReq req) =>
        Task.FromResult(new SCIdleStateReportRsp { IsIdle = req.IsIdle });

    // The client reports its text language on every login, so the server only validates and echoes it.
    [RequireLogin(LoginRequirement.Account)]
    [GameHandler(EClientServerCmds.CsSetLanguageReq)]
    public Task<SCSetLanguageRsp> Language(NetContext ctx, CSSetLanguageReq req) => Task.FromResult(new SCSetLanguageRsp {
        Result = ValidLanguage(req.Language) ? 0 : (int)EnmTextCode.EnmTextParamNotValid, Language = req.Language
    });

    /// <summary>The protocol limit includes the terminating null byte.</summary>
    public static bool ValidLanguage(ByteString key) => key.Length is > 0 and < (int)EnmSizeLimit.MaxClientLanguageLen
                                                        && key.All(value => char.IsAsciiLetterOrDigit((char)value) || value is (byte)'_' or (byte)'-');
}
