using Microsoft.EntityFrameworkCore;

namespace Lunaria.SdkServer.Services;

/// <summary>
/// The client keeps its last login and offers it again at the next start (fetchCurrentToken).
/// Sessions are saved so that this still works after the SDK server restarts.
/// </summary>
public sealed partial class SessionStore
{
    /// <summary>Creates the table in databases made before sessions were saved, then loads the sessions still valid.</summary>
    public async Task<int> LoadAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS sessions (
                hei_token TEXT NOT NULL PRIMARY KEY,
                channel_token TEXT NOT NULL,
                sdk_uid TEXT NOT NULL,
                user_id TEXT NOT NULL,
                email TEXT NOT NULL,
                channel_uid TEXT NOT NULL,
                channel_name TEXT NOT NULL,
                sub_channel_name TEXT NOT NULL,
                expires_at BIGINT NOT NULL
            )
            """, ct).ConfigureAwait(false);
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
