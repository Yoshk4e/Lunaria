using Google.Protobuf;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Entities;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.GameServer.Services;

public sealed class SocialViews(SocialRepository social, ProfileRepository profiles, GameServerRuntime runtime, GameData assets)
{
    public async Task<IReadOnlyList<FriendData>> FriendsAsync(long role)
    {
        var result = new List<FriendData>();

        foreach (var row in (await social.ReadAsync(role)).Where(row => row.RoleId == role && row.Kind == SocialRelationKind.Friend)
                 .OrderBy(row => row.PeerId))
            result.Add(new FriendData {
                ProfileData = await ProfileAsync(row.PeerId), RemarkName = ByteString.CopyFrom(row.Remark),
                AddFriendTime = (ulong)row.Since, IsOnline = runtime.Sessions.ForRole(row.PeerId) is not null,
                LastOnlineTime = await social.LastActiveAsync(row.PeerId)
            });
        return result;
    }

    public async Task<IReadOnlyList<FriendApplyData>> ApplicationsAsync(long role, bool incoming)
    {
        var result = new List<FriendApplyData>();

        foreach (var row in (await social.ReadAsync(role)).Where(row =>
                     row.Kind == SocialRelationKind.Application && (incoming ? row.PeerId == role : row.RoleId == role)))
        {
            var peer = incoming ? row.RoleId : row.PeerId;

            result.Add(new FriendApplyData {
                ProfileData = await ProfileAsync(peer), ApplyTime = (ulong)row.Since,
                ExpireTime = checked((ulong)(row.Since + assets.Friends.ApplicationLifetime)),
                IsOnline = runtime.Sessions.ForRole(peer) is not null,
                LastOnlineTime = await social.LastActiveAsync(peer)
            });
        }
        return result;
    }

    public async Task<(ulong Id, ulong Expires)[]> IncomingApplicationRedPointsAsync(long role) =>
        (await social.ReadAsync(role)).Where(row => row.Kind == SocialRelationKind.Application && row.PeerId == role)
            .Select(row => ((ulong)row.RoleId, checked((ulong)(row.Since + assets.Friends.ApplicationLifetime)))).ToArray();

    public async Task<IReadOnlyList<FriendBlacklistData>> BlacklistAsync(long role)
    {
        var result = new List<FriendBlacklistData>();

        foreach (var row in (await social.ReadAsync(role)).Where(row => row.RoleId == role && row.Kind == SocialRelationKind.Block))
            result.Add(new FriendBlacklistData {
                ProfileData = await ProfileAsync(row.PeerId), AddTime = (ulong)row.Since,
                IsOnline = runtime.Sessions.ForRole(row.PeerId) is not null, LastOnlineTime = await social.LastActiveAsync(row.PeerId)
            });
        return result;
    }

    public async Task NotifyAsync(long role)
    {
        if (runtime.Sessions.ForRole(role) is not { } handle) return;

        handle.TryNotify(role, new SCFriendListChangedNtf { FriendList = { await FriendsAsync(role) } });
        handle.TryNotify(role, new SCFriendReceivedApplyListChangedNtf { ReceivedApplyList = { await ApplicationsAsync(role, true) } });
        handle.TryNotify(role, new SCFriendSentApplyListChangedNtf { SentApplyList = { await ApplicationsAsync(role, false) } });
        handle.TryNotify(role, new SCFriendBlacklistChangedNtf { Blacklist = { await BlacklistAsync(role) } });
    }

    public async Task<ProfileData> ProfileAsync(long role)
    {
        var player = await profiles.ReadAsync((ulong)role);
        if (player is null) return new() { Uid = (ulong)role };

        var data = player.ProfileData();

        return new() {
            Uid = data.Uid, Name = data.Name, NameCode = data.NameCode, Gender = data.Gender, HeadIconId = data.HeadIconId,
            HeadFrameId = data.HeadFrameId, TitleId = data.TitleId, DecorationId = data.DecorationId, Level = data.Level,
            PlatformData = data.PlatformData, ProfileVisibility = data.ProfileVisibility
        };
    }
}
