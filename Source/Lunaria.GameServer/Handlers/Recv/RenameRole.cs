using System.Data.Common;
using Google.Protobuf;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Text;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleRenameRole(RoleRepository repo, ILogger<HandleRenameRole> logger)
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRenameRole)]
    public async Task<SCRenameRole> OnRenameRole(NetContext ctx, CSRenameRole req)
    {
        var (result, row) = await RenameAsync(ctx, req.NewName, RoleNameTarget.Protagonist);
        return new SCRenameRole {
            Result = result,
            NewName = req.NewName,
            NameCode = result == 0 ? row!.NameCode : 0,
            NextRenameTime = row?.NextRenameTime ?? 0
        };
    }

    [RequireLogin]
    [GameHandler(EClientServerCmds.CsRenameSecondRole)]
    public async Task<SCRenameSecondRole> OnRenameSecondRole(NetContext ctx, CSRenameSecondRole req)
    {
        var (result, row) = await RenameAsync(ctx, req.NewName, RoleNameTarget.Twin);
        return new SCRenameSecondRole {
            Result = result,
            NewName = req.NewName,
            NextSecondRenameTime = row?.NextSecondRenameTime ?? 0
        };
    }

    private async Task<(int Result, RoleRow? Row)> RenameAsync(NetContext ctx, ByteString newName, RoleNameTarget target)
    {
        var player = ctx.Player;
        if (player.Account.Id is not {} accountId || player.Roles.Active() is not { Initialized: true } role)
            return ((int)EnmTextCode.EnmTextNotAccLogin, null);
        if (ctx.Assets.FunctionDisable.IsDisabled(SystemFunction.RenameUI))
            return ((int)EnmTextCode.EnmTextSystemDisabledByAdmin, null);
        if (!player.IsSystemUnlocked((uint)SystemFunction.RenameUI))
            return ((int)EnmTextCode.EnmTextNotUnlock, null);

        var profile = ctx.Assets.Profiles;
        if (TextValidator.ValidateProfileName(newName.Span, ctx.Assets.RoleNaming, profile) is {} error)
            return (error, null);

        var name = TextValidator.AsUtf8(newName.Span)!;
        var interval = target == RoleNameTarget.Twin ? profile.SecondRenameInterval : profile.RenameInterval;
        EnmTextCode result;
        RoleRow? row;
        try
        {
            (result, row) = await repo.RenameAsync(accountId, role.Id, target, name, player.UtcNow, interval);
        }
        catch (RoleRepositoryException ex) when (ex.Error == RoleRepositoryError.NameCodeExhausted)
        {
            return ((int)EnmTextCode.EnmTextNameCodeExhausted, null);
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException)
        {
            logger.LogError(ex, "role {RoleId} rename failed", role.Id);
            return ((int)EnmTextCode.EnmTextNameAllocBusy, null);
        }

        if (result == EnmTextCode.EnmTextOk) player.Roles.Refresh(row!);
        return ((int)result, row);
    }
}
