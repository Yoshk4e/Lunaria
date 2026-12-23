using System.Collections.Concurrent;

namespace Lunaria.SdkServer.Services;

public sealed partial class SessionStore
{
    private const int PassportTicketLifetimeSeconds = 300;
    private readonly ConcurrentDictionary<(string Token, string Device), PassportTicket> _passportTickets = [];

    public string? AuthorizePassport(SessionEntry session, string device)
    {
        if (string.IsNullOrWhiteSpace(device) || Get(session.HeiToken) != session) return null;
        var now = _time.GetUtcNow().ToUnixTimeSeconds();
        var expiry = Math.Min(session.ExpiresAtUnixSeconds, now + PassportTicketLifetimeSeconds);
        var ticket = _passportTickets.AddOrUpdate((session.HeiToken, device),
            _ => new(RandomToken(32), session, expiry),
            (_, previous) => previous.ExpiresAt > now ? previous : new(RandomToken(32), session, expiry));
        return ticket.Value;
    }

    /// <summary>Passport tickets grant only access to their session and device.</summary>
    public SessionEntry? GetByPassportTicket(string ticket, string device)
    {
        var now = _time.GetUtcNow().ToUnixTimeSeconds();
        var grant = _passportTickets.FirstOrDefault(pair => pair.Key.Device == device && pair.Value.Value == ticket).Value;
        return grant is not null && grant.ExpiresAt > now && Get(grant.Session.HeiToken) == grant.Session
            ? grant.Session : null;
    }

    private void RemoveExpiredPassportTickets(long now)
    {
        foreach (var pair in _passportTickets.Where(pair => pair.Value.ExpiresAt <= now))
            _passportTickets.TryRemove(pair.Key, out _);
    }

    private sealed record PassportTicket(string Value, SessionEntry Session, long ExpiresAt);
}
