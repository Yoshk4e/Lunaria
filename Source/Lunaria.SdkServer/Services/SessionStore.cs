using System.Collections.Concurrent;
using System.Security.Cryptography;
using Lunaria.SdkServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaria.SdkServer.Services;


public sealed partial class SessionStore(IDbContextFactory<SdkDbContext> factory, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, SessionEntry> _sessions = [];
    private readonly ConcurrentDictionary<string, SessionEntry> _channels = [];
    private readonly ConcurrentDictionary<string, SessionEntry> _sdkUids = [];
    private readonly ConcurrentDictionary<DeviceBinding, byte> _devices = [];

    public SessionEntry CreateSession(
        Guid userId,
        string email,
        long ttlSeconds,
        string channelName,
        string subChannelName
    )
    {
        var heiToken = RandomToken(33);
        var channelToken = RandomToken(129);
        var sdkUid = RandomToken(21);
        // Stable per account: the game server keys its accounts by channel uid, the client sends no userid.
        var channelUid = userId.ToString("N");

        var entry = new SessionEntry(
            userId,
            email,
            sdkUid,
            channelUid,
            _time.GetUtcNow().ToUnixTimeSeconds() + ttlSeconds) {
            HeiToken = heiToken,
            ChannelToken = channelToken,
            ChannelName = channelName,
            SubChannelName = subChannelName
        };

        Save(entry);
        Index(entry);
        return entry;
    }

    /// <summary>Extends a session under the same tokens, which the client goes on using.</summary>
    public SessionEntry Renew(SessionEntry entry, long ttlSeconds)
    {
        var renewed = entry with { ExpiresAtUnixSeconds = _time.GetUtcNow().ToUnixTimeSeconds() + ttlSeconds };
        SaveExpiry(renewed);
        Index(renewed);
        return renewed;
    }

    private void Index(SessionEntry entry)
    {
        _sessions[entry.HeiToken] = entry;
        _channels[entry.ChannelToken] = entry;
        _sdkUids[entry.SdkUid] = entry;
    }

    public SessionEntry? Get(string heiToken) =>
        FindActive(_sessions, heiToken);

    public SessionEntry? GetByChannelToken(string channelToken) => FindActive(_channels, channelToken);

    public SessionEntry? GetBySdkUid(string sdkUid) => FindActive(_sdkUids, sdkUid);

    public bool IsDeviceBound(SessionEntry entry, string udid, string boardUuid) =>
        _devices.ContainsKey(new DeviceBinding(entry.UserId, udid, boardUuid));

    public void BindDevice(SessionEntry entry, string udid, string boardUuid) =>
        _devices[new DeviceBinding(entry.UserId, udid, boardUuid)] = 0;

    private SessionEntry? FindActive(ConcurrentDictionary<string, SessionEntry> index, string key)
    {
        if (string.IsNullOrEmpty(key) || !index.TryGetValue(key, out var entry))
            return null;
        if (entry.ExpiresAtUnixSeconds > _time.GetUtcNow().ToUnixTimeSeconds())
            return entry;
        Remove(entry);
        return null;
    }

    /// <summary>Removes the session as the caller saw it. One renewed in the meantime has the same tokens and stays.</summary>
    private bool Remove(SessionEntry entry)
    {
        var removed = _sessions.TryRemove(KeyValuePair.Create(entry.HeiToken, entry));
        _channels.TryRemove(KeyValuePair.Create(entry.ChannelToken, entry));
        _sdkUids.TryRemove(KeyValuePair.Create(entry.SdkUid, entry));
        return removed;
    }

    public int RemoveExpired()
    {
        var now = _time.GetUtcNow().ToUnixTimeSeconds();
        RemoveExpiredPassportTickets(now);
        var expired = _sessions.Values.Where(entry => entry.ExpiresAtUnixSeconds <= now).ToList();
        // First, so that a failure leaves both copies for the next cleanup.
        DeleteSaved(now);
        return expired.Count(Remove);
    }

    private static string RandomToken(int byteCount)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteCount);
        return Convert.ToBase64String(bytes);
    }

    public sealed record SessionEntry(
        Guid UserId,
        string Email,
        string SdkUid,
        string ChannelUid,
        long ExpiresAtUnixSeconds
    )
    {
        public required string HeiToken { get; init; }
        public required string ChannelToken { get; init; }
        public required string ChannelName { get; init; }
        public required string SubChannelName { get; init; }
    }

    private sealed record DeviceBinding(Guid UserId, string Udid, string BoardUuid);
}
