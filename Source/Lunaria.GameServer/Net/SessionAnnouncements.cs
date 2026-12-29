using Lunaria.Game.Resources;
using Lunaria.Game.World;
using Msg;

namespace Lunaria.GameServer.Net;

internal sealed class SessionAnnouncements(IReadOnlyList<ScheduledAnnouncement> announcements)
{
    private const uint ScheduledMarquee = 2;
    private static readonly TimeSpan BannerDisplayTime = TimeSpan.FromSeconds(10);
    private static readonly string[] ClientLanguages = [
        "zh_CN", "en_US", "ja_JP", "ko_KR", "zh_TW", "de_DE", "fr_FR", "ru_RU", "th_TH", "es_LA", "id_ID", "pt_BR"
    ];

    private readonly HashSet<uint> _opened = [];
    private readonly HashSet<uint> _displayed = [];
    private DateTimeOffset _nextBannerAt;

    public async ValueTask PublishAsync(NetContext context)
    {
        if (announcements.Count == 0 || !context.Player.HasActiveRole || context.Player.Map.Phase != MapPhase.Loaded)
            return;

        var now = context.Player.UtcNow;
        var active = announcements.Where(announcement => announcement.IsPublished(now)).ToArray();
        var newIds = active.Where(announcement => !_opened.Contains(announcement.Id))
            .Select(announcement => (int)announcement.Id).ToArray();
        if (newIds.Length > 0)
        {
            await context.NotifyAsync(new SCNoticeOpenNtf { NoticeIds = { newIds } }).ConfigureAwait(false);
            _opened.UnionWith(newIds.Select(id => (uint)id));
        }

        if (now < _nextBannerAt)
            return;

        var next = active.FirstOrDefault(announcement => announcement.Banner is not null && !_displayed.Contains(announcement.Id));
        if (next?.Banner is not { } text)
            return;

        var duration = next.EndsAt - now;
        if (duration > BannerDisplayTime)
            duration = BannerDisplayTime;

        var endsAt = now + duration;
        var marquee = new MarqueeData {
            MarqueeId = next.Id,
            TimerType = ScheduledMarquee,
            PushTime = (ulong)now.ToUnixTimeMilliseconds(),
            Duration = (uint)Math.Ceiling(duration.TotalSeconds),
            EndTime = (ulong)endsAt.ToUnixTimeMilliseconds()
        };
        marquee.ContentList.AddRange(ClientLanguages.Select(language => new MarqueeContentData { LanguageType = language, Content = text }));
        await context.NotifyAsync(new SCMarqueeNtf { Marquees = { marquee } }).ConfigureAwait(false);
        _displayed.Add(next.Id);
        // The client hides the shared banner when the previous message expires on its next UI tick.
        _nextBannerAt = endsAt.AddSeconds(ClientSession.HeartbeatTicks);
    }
}
