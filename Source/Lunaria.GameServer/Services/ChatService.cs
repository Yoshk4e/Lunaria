using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Microsoft.EntityFrameworkCore;
using Msg;

namespace Lunaria.GameServer.Services;

public sealed class ChatService(
    ProfileRepository profiles,
    SocialRepository social,
    ChatRepository chats,
    IDbContextFactory<GameDbContext> factory
)
{
    public async Task<(int Code, ChatMuteInfo? Mute)> CheckAsync(NetContext ctx, ulong peer)
    {
        var self = ctx.Player;
        if (ctx.Assets.FunctionDisable.IsDisabled(SystemFunction.ChatUI)) return ((int)EnmTextCode.EnmTextSystemDisabledByAdmin, null);

        if (peer == 0 || peer > long.MaxValue || peer == (ulong)self.Roles.Active()!.Id)
            return ((int)EnmTextCode.EnmTextChatTargetInvalid, null);

        await using var db = await factory.CreateDbContextAsync();
        var mute = await db.ChatMutes.FindAsync(self.Roles.Active()!.Id);

        if (mute is not null && (mute.EndTime == -1 || mute.EndTime > self.UtcNow.ToUnixTimeSeconds()))
            return ((int)EnmTextCode.EnmTextChatMuted, new() { Reason = mute.Reason, EndTime = mute.EndTime });

        var rows = await social.ReadAsync(self.Roles.Active()!.Id);

        if (rows.Any(row => row.RoleId == self.Roles.Active()!.Id && row.PeerId == (long)peer && row.Kind == SocialRelationKind.Block))
            return ((int)EnmTextCode.EnmTextChatInMyBlacklist, null);

        if (!rows.Any(row => row.RoleId == self.Roles.Active()!.Id && row.PeerId == (long)peer && row.Kind == SocialRelationKind.Friend))
            return ((int)EnmTextCode.EnmTextChatNotFriend, null);

        var target = await profiles.ReadAsync(peer);
        if (target is null) return ((int)EnmTextCode.EnmTextChatTargetInvalid, null);

        return (PrivacyCode(self, target), null);
    }

    public async Task<SCChatSendMsg> SendAsync(NetContext ctx, CSChatSendMsg req)
    {
        if (ctx.Assets.FunctionDisable.IsDisabled(SystemFunction.ChatUI))
            return new() { Result = (int)EnmTextCode.EnmTextSystemDisabledByAdmin, PeerRoleId = req.PeerRoleId };

        if (req.PeerRoleId == 0 || req.PeerRoleId > long.MaxValue || req.PeerRoleId == (ulong)ctx.Player.Roles.Active()!.Id)
            return new() { Result = (int)EnmTextCode.EnmTextChatTargetInvalid, PeerRoleId = req.PeerRoleId };

        var invalid = ctx.Assets.Chat.Validate(req);
        if (invalid != 0) return new() { Result = invalid, PeerRoleId = req.PeerRoleId };

        var check = await CheckAsync(ctx, req.PeerRoleId);
        if (check.Code != 0) return new() { Result = check.Code, PeerRoleId = req.PeerRoleId, MuteInfo = check.Mute };

        var result = await chats.SendAsync(ctx.Player.Roles.Active()!.Id, (long)req.PeerRoleId, req, ctx.Player.UtcNow);

        if (result.Msg is {} message)
            ctx.Runtime.Sessions.ForRole((long)req.PeerRoleId)?.TryNotify((long)req.PeerRoleId, new SCChatMsgNtf { Msg = message });
        return result;
    }

    private static int PrivacyCode(Player self, Player peer)
    {
        var own = self.Profiles;
        var other = peer.Profiles;
        var crossesPlatform = own.State.Platform.Platform != other.State.Platform.Platform;

        if (crossesPlatform && own.Setting(EnmFriendSettingType.FriendSettingPsCrossPlayRestricted) != 0)
            return (int)EnmTextCode.EnmTextChatSelfPsCrossPlayRestricted;

        if (crossesPlatform && other.Setting(EnmFriendSettingType.FriendSettingPsCrossPlayRestricted) != 0)
            return (int)EnmTextCode.EnmTextChatPsCrossPlayRestricted;

        if (own.Setting(EnmFriendSettingType.FriendSettingPsCommunicationRestricted) != 0)
            return (int)EnmTextCode.EnmTextChatPsCommunicationRestricted;

        if (own.Setting(EnmFriendSettingType.FriendSettingSdkSocialRestricted) != 0)
            return (int)EnmTextCode.EnmTextSdkSocialRestricted;

        if (other.Setting(EnmFriendSettingType.FriendSettingSdkSocialRestricted) != 0)
            return (int)EnmTextCode.EnmTextSdkSocialPeerRestricted;

        return own.Setting(EnmFriendSettingType.FriendSettingAllowChat) == 0 ||
               other.Setting(EnmFriendSettingType.FriendSettingAllowChat) == 0 ?
            (int)EnmTextCode.EnmTextChatPeerRefuseChat :
            0;
    }
}
