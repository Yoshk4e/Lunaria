using Google.Protobuf;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleNoticeList
{
    [RequireLogin]
    [GameHandler(EClientServerCmds.CsReqNoticeList)]
    public Task<SCNoticeList> OnPacket(NetContext ctx, CSNoticeList req)
    {
        var reply = new SCNoticeList { Result = 0 };

        var now = ctx.Player.UtcNow;
        var scheduled = ctx.Assets.Policy.Announcements.Where(notice => notice.IsPublished(now));
        foreach (var notice in scheduled)
        {
            var startsAt = (ulong)notice.StartsAt.ToUnixTimeMilliseconds();
            var title = ByteString.CopyFromUtf8(notice.Title);
            reply.NoticeList.Add(new NoticeData {
                NoticeId = notice.Id,
                NoticeType = (uint)notice.Kind,
                ShortTitle = title,
                LongTitle = title,
                Content = ByteString.CopyFromUtf8(notice.Content),
                CreateTime = startsAt,
                PushTime = startsAt,
                EndTime = (ulong)notice.EndsAt.ToUnixTimeMilliseconds(),
                LoginForcePopup = notice.LoginForcePopup ? 1u : 0u
            });
        }

        var scheduledIds = reply.NoticeList.Select(notice => notice.NoticeId).ToHashSet();
        foreach (var notice in ctx.Assets.Notices.Published(now).Where(notice => !scheduledIds.Contains(notice.NoticeId)))
        {
            reply.NoticeList.Add(new NoticeData {
                NoticeId = notice.NoticeId,
                NoticeType = notice.NoticeType,
                ShortTitle = ByteString.CopyFromUtf8(notice.ShortTitle),
                LongTitle = ByteString.CopyFromUtf8(notice.LongTitle),
                Content = ByteString.CopyFromUtf8(notice.Content),
                CreateTime = (ulong)notice.CreateTime,
                PushTime = (ulong)notice.PushTime,
                EndTime = (ulong)notice.EndTime,
                LoginForcePopup = notice.LoginForcePopup ? 1u : 0u
            });
        }

        return Task.FromResult(reply);
    }
}
