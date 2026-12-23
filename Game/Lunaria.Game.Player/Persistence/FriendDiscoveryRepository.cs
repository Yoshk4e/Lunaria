using System.Globalization;
using System.Text.Json;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Microsoft.EntityFrameworkCore;
using Msg;

namespace Lunaria.Game.Player.Persistence;

public enum FriendSearchKind
{
    Invalid,
    RoleId,
    NameCode,
    Prefix
}

public sealed record FriendSearchQuery(FriendSearchKind Kind, string Name, long RoleId, int NameCode)
{
    public static FriendSearchQuery Parse(string text)
    {
        var separator = text.LastIndexOf('#');

        if (separator >= 0)
            return separator > 0 && int.TryParse(text.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var code) &&
                   code > 0 ?
                new(FriendSearchKind.NameCode, text[..separator], 0, code) :
                new(FriendSearchKind.Invalid, "", 0, 0);

        if (text.All(char.IsAsciiDigit) && text.Any(character => character != '0'))
            return new(FriendSearchKind.RoleId, "",
                long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var role) ? role : 0, 0);

        return new(FriendSearchKind.Prefix, text, 0, 0);
    }
}

public sealed record FriendDiscoveryCandidate(long RoleId, ProfileState Profile, DateTime LastActive)
{
    public int Setting(EnmFriendSettingType type) =>
        Profile.Settings.TryGetValue(type, out var value) ? value : ProfileManager.DefaultSetting(type);
}

public sealed record FriendSearchPage(IReadOnlyList<FriendDiscoveryCandidate> Candidates, int NextOffset, bool HasMore);

public sealed class FriendDiscoveryRepository(IDbContextFactory<GameDbContext> factory, GameData assets)
{
    private const string VersionSection = "schema_version";

    private sealed class CandidateRow
    {
        public long RoleId { get; init; }
        public string Name { get; init; } = "";
        public int NameCode { get; init; }
        public DateTime LastActive { get; init; }
        public string ProfileJson { get; init; } = "";
    }

    public async Task<FriendSearchPage> SearchAsync(FriendSearchQuery search, int offset)
    {
        await using var db = await factory.CreateDbContextAsync();
        var query = Candidates(db);

        if (search.Kind == FriendSearchKind.RoleId) query = query.Where(row => row.RoleId == search.RoleId);
        else if (search.Kind == FriendSearchKind.NameCode)
            query = query.Where(row => row.Name == search.Name && row.NameCode == search.NameCode);
        else if (search.Kind == FriendSearchKind.Prefix)
        {
            var pattern = search.Name.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(row => EF.Functions.Like(row.Name, pattern, "\\"));
        } else throw new ArgumentException("Invalid friend search kind", nameof(search));

        if (search.Kind != FriendSearchKind.Prefix)
        {
            var single = await query.SingleOrDefaultAsync();
            return new(single is null ? [] : [Read(single)], 0, false);
        }
        var limit = Math.Min((int)EnmSizeLimit.MaxFriendSearchResultNum, (int)EnmSizeLimit.MaxFriendSearchOffset - offset);
        if (limit <= 0) return new([], offset, false);

        var rows = await query.OrderBy(row => row.Name).ThenBy(row => row.RoleId).Skip(offset).Take(limit + 1).ToArrayAsync();
        var next = offset + Math.Min(limit, rows.Length);
        return new(rows.Take(limit).Select(Read).ToArray(), next, rows.Length > limit && next < (int)EnmSizeLimit.MaxFriendSearchOffset);
    }

    public async Task<IReadOnlyList<FriendDiscoveryCandidate>> RecommendationsAsync(IReadOnlySet<long> excluded)
    {
        await using var db = await factory.CreateDbContextAsync();
        var ids = excluded.ToArray();

        var rows = await Candidates(db).Where(row => !ids.Contains(row.RoleId)).OrderByDescending(row => row.LastActive)
            .ThenBy(row => row.RoleId)
            .Take(assets.Policy.FriendDiscovery.RecommendationCandidateLimit).ToArrayAsync();
        return rows.Select(Read).ToArray();
    }

    private static IQueryable<CandidateRow> Candidates(GameDbContext db)
    {
        var version = RoleSaveMigrations.CurrentVersion.ToString(CultureInfo.InvariantCulture);

        return from role in db.Roles.AsNoTracking()
            join profile in db.RoleSaveSections on role.Id equals profile.RoleId
            join schema in db.RoleSaveSections on role.Id equals schema.RoleId
            where role.Initialized && profile.Name == nameof(RoleSaveDocument.Profile) && schema.Name == VersionSection &&
                  schema.State == version
            select new CandidateRow
                { RoleId = role.Id, Name = role.Name, NameCode = role.NameCode, LastActive = role.UpdatedAt, ProfileJson = profile.State };
    }

    private static FriendDiscoveryCandidate Read(CandidateRow row)
    {
        var profile = JsonSerializer.Deserialize<ProfileState>(row.ProfileJson, SaveJson.Options)
                      ?? throw new InvalidDataException($"Missing profile state for discovered role {row.RoleId}");
        return new(row.RoleId, profile, row.LastActive);
    }
}
