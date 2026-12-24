using Google.Protobuf;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Text;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleInitRoleGenderAndName(
    RoleRepository repo,
    ILogger<HandleInitRoleGenderAndName> logger
)
{
    [RequireLogin(LoginRequirement.Account)]
    [GameHandler(EClientServerCmds.CsInitRoleGenderAndName)]
    public async Task<SCInitRoleGenderAndName> OnPacket(
        NetContext ctx,
        CSInitRoleGenderAndName req
    )
    {
        var roles = ctx.Player.Roles;
        var target = roles.NamingTarget();

        if (target is null)
            return Reply(req, NamingOutcome.Rejected((int)EnmTextCode.EnmTextNotAccLogin), null);

        if (!Enum.IsDefined((RoleLanguage)req.LanguageId))
            return Reply(req, NamingOutcome.Rejected((int)EnmTextCode.EnmTextInitNameLanguageInvalid), target);

        var outcome = roles.CheckNaming(req.Gender, req.RoleName.Span, req.SecondRoleName.Span, ctx.Assets.RoleNaming);
        if (!outcome.AllOk) return Reply(req, outcome, target);

        try
        {
            var named = target with {
                Gender = (int)req.Gender,
                Name = TextValidator.AsUtf8(req.RoleName.Span)!,
                SecondName = TextValidator.AsUtf8(req.SecondRoleName.Span)!
            };
            var row = await repo.InitializeNamingAsync(ctx.Player.Account.Id!.Value, named, ctx.Player.UtcNow).ConfigureAwait(false);
            roles.Refresh(row);
            ctx.Player.ApplyStarterSelection();
            logger.LogInformation("role {RoleId} named with discriminator {NameCode}", row.Id, row.NameCode);
            return Reply(req, NamingOutcome.Ok, roles.Get(row.Id));
        }
        catch (RoleRepositoryException ex) when (ex.Error == RoleRepositoryError.NameCodeExhausted)
        {
            return Reply(req, NamingOutcome.Rejected((int)EnmTextCode.EnmTextNameCodeExhausted), target);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "role {RoleId} naming failed", target.Id);
            return Reply(req, NamingOutcome.Rejected((int)EnmTextCode.EnmTextNameAllocBusy), target);
        }
    }

    private static SCInitRoleGenderAndName Reply(CSInitRoleGenderAndName req, NamingOutcome outcome, RoleState? role)
    {
        var initialized = role is { Initialized: true };

        return new SCInitRoleGenderAndName {
            Gender = initialized ? (EnmGender)role!.Gender : req.Gender,
            GenderResult = outcome.GenderResult,
            RoleName = initialized ? ByteString.CopyFromUtf8(role!.Name) : req.RoleName,
            RoleNameResult = outcome.RoleNameResult,
            SecondRoleName = initialized ? ByteString.CopyFromUtf8(role!.SecondName) : req.SecondRoleName,
            SecondRoleNameResult = outcome.SecondRoleNameResult,
            NameCode = role?.NameCode ?? 0,
            NextRenameTime = role?.NextRenameTime ?? 0
        };
    }
}
