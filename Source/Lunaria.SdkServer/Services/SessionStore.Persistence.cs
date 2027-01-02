using Microsoft.EntityFrameworkCore;

namespace Lunaria.SdkServer.Services;

/// <summary>
/// The client keeps its last login and offers it again at the next start (fetchCurrentToken).
/// Sessions are saved so that this still works after the SDK server restarts.
/// </summary>
public sealed partial class SessionStore
{
    /// <summary>Restore sessions that have not expired.</summary>
    public async Task<int> LoadAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var now = _time.GetUtcNow().ToUnixTimeSeconds();
        var active = await db.Sessions.AsNoTracking().Where(entry => entry.ExpiresAtUnixSeconds > now)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var entry in active) Index(entry);
        return active.Count;
    }

    private void Save(SessionEntry entry)
    {
        using var db = factory.CreateDbContext();
        db.Sessions.Add(entry);
        db.SaveChanges();
    }

    private void SaveExpiry(SessionEntry entry)
    {
        using var db = factory.CreateDbContext();
        var updated = db.Sessions.Where(saved => saved.HeiToken == entry.HeiToken)
            .ExecuteUpdate(row => row.SetProperty(saved => saved.ExpiresAtUnixSeconds, entry.ExpiresAtUnixSeconds));
        if (updated != 0) return;

        // The session expired and was cleaned up after the caller looked it up.
        db.Sessions.Add(entry);
        db.SaveChanges();
    }

    private void DeleteSaved(long now)
    {
        using var db = factory.CreateDbContext();
        db.Sessions.Where(entry => entry.ExpiresAtUnixSeconds <= now).ExecuteDelete();
    }
}
