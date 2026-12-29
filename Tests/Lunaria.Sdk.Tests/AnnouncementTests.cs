using System.Text.Json;
using Lunaria.Game.Resources;
using Lunaria.SdkServer;
using Lunaria.SdkServer.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Xunit;

namespace Lunaria.Tests;

public sealed class AnnouncementTests
{
    [Fact]
    public void AnnouncementUsesPublicationWindow()
    {
        var now = DateTimeOffset.UnixEpoch.AddDays(1);
        var maintenance = new ScheduledAnnouncement {
            Id = 1,
            Kind = AnnouncementKind.Maintenance,
            StartsAt = now,
            EndsAt = now.AddMinutes(15),
            Title = "Maintenance",
            Content = "Maintenance begins in 15 minutes."
        };
        var policy = new GameplayPolicy {
            Announcements = [
                maintenance,
                maintenance with { Id = 2, StartsAt = now.AddMinutes(1) },
                maintenance with { Id = 3, StartsAt = now.AddMinutes(-1), EndsAt = now }
            ]
        };
        var controller = new BootstrapController(Options.Create(new SdkServerOptions()), new FixedClock(now));

        var response = Assert.IsType<OkObjectResult>(controller.Announcements(policy));
        var json = JsonSerializer.SerializeToElement(response.Value);
        var notice = Assert.Single(json.GetProperty("ret").GetProperty("data").EnumerateArray());
        Assert.Equal(maintenance.Id, notice.GetProperty("noticeId").GetUInt32());
        Assert.Equal(maintenance.EndsAt.ToUnixTimeMilliseconds(), notice.GetProperty("endTime").GetInt64());
        var content = Assert.Single(notice.GetProperty("contentList").EnumerateArray());
        Assert.Equal(maintenance.Content, content.GetProperty("noticeContent").GetString());
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
