namespace Lunaria.Game.Resources;

public enum AnnouncementKind : uint
{
    Maintenance = 1,
    General = 2
}

public sealed record ScheduledAnnouncement
{
    public uint Id { get; init; }
    public AnnouncementKind Kind { get; init; } = AnnouncementKind.General;
    public DateTimeOffset StartsAt { get; init; }
    public DateTimeOffset EndsAt { get; init; }
    public string Title { get; init; } = "";
    public string Content { get; init; } = "";
    public string? Banner { get; init; }
    public bool LoginForcePopup { get; init; }

    public bool IsPublished(DateTimeOffset now) => StartsAt <= now && now < EndsAt;

    internal bool IsValid() => Id is > 0 and <= int.MaxValue && Enum.IsDefined(Kind)
        && StartsAt >= DateTimeOffset.UnixEpoch && EndsAt > StartsAt
        && !string.IsNullOrWhiteSpace(Title) && !string.IsNullOrWhiteSpace(Content)
        && (Banner is null || !string.IsNullOrWhiteSpace(Banner));
}
