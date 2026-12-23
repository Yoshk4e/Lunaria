using Google.Protobuf;
using Lunaria.Game.Resources.Tables;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleProfileChanges
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileChangeHeadIconReq)]
    public Task<SCProfileChangeHeadIconRsp> Icon(NetContext ctx, CSProfileChangeHeadIconReq req) => Task.FromResult(
        new SCProfileChangeHeadIconRsp {
            Result = ctx.Player.ChangeProfileCosmetic(ProfileCosmetic.HeadIcon, req.HeadIconId),
            HeadIconId = checked((int)ctx.Player.Profiles.State.HeadIcon)
        });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileChangeHeadFrameReq)]
    public Task<SCProfileChangeHeadFrameRsp> Frame(NetContext ctx, CSProfileChangeHeadFrameReq req) => Task.FromResult(
        new SCProfileChangeHeadFrameRsp {
            Result = ctx.Player.ChangeProfileCosmetic(ProfileCosmetic.HeadFrame, req.HeadFrameId),
            HeadFrameId = checked((int)ctx.Player.Profiles.State.HeadFrame)
        });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileChangeTitleReq)]
    public Task<SCProfileChangeTitleRsp> Title(NetContext ctx, CSProfileChangeTitleReq req) => Task.FromResult(new SCProfileChangeTitleRsp {
        Result = ctx.Player.ChangeProfileCosmetic(ProfileCosmetic.Title, req.TitleId), TitleId = checked((int)ctx.Player.Profiles.State.Title)
    });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileChangeDecorationReq)]
    public Task<SCProfileChangeDecorationRsp> Decoration(NetContext ctx, CSProfileChangeDecorationReq req) => Task.FromResult(
        new SCProfileChangeDecorationRsp {
            Result = ctx.Player.ChangeProfileCosmetic(ProfileCosmetic.Decoration, req.DecorationId),
            DecorationId = checked((int)ctx.Player.Profiles.State.Decoration)
        });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileIntroductionReq)]
    public Task<SCProfileIntroductionRsp> Introduction(NetContext ctx, CSProfileIntroductionReq req) => Task.FromResult(
        new SCProfileIntroductionRsp {
            Result = ctx.Player.ChangeProfileIntroduction(req.Introduction),
            Introduction = ByteString.CopyFromUtf8(ctx.Player.Profiles.State.Introduction)
        });

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsProfileChangeDisplayCharactersReq)]
    public Task<SCProfileChangeDisplayCharactersRsp> Characters(NetContext ctx, CSProfileChangeDisplayCharactersReq req)
    {
        var code = ctx.Player.ChangeProfileCharacters(req.DisplayCharacterIdList);

        return Task.FromResult(new SCProfileChangeDisplayCharactersRsp
            { Result = code, DisplayCharacterList = { ctx.Player.ProfileCharacters() } });
    }
}
