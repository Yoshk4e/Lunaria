using Google.Protobuf;
using Lunaria.Common.Tracking;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record FriendSearchCursor(int Offset, IReadOnlyList<byte> Token);
public sealed record FriendSearchSession(string Keyword, IReadOnlyList<FriendSearchCursor> Pages);
public sealed record FriendRecommendation(ulong RoleId, long ShownAt);

public sealed record FriendDiscoverySave
{
    public long NextSearch { get; init; }
    public long NextRecommendation { get; init; }
    public FriendSearchSession? Search { get; init; }
    public IReadOnlyList<FriendRecommendation> Recommendations { get; init; } = [];
}

public readonly record struct FriendSearchPosition(int Code, int Offset);

public sealed partial class FriendDiscoveryManager(FriendAssets assets, TimeSpan searchCooldown) : TrackedObject
{
    private const int CursorBytes = 16;
    private FriendDiscoverySave __tracked_state = new();
    [Tracked] private partial FriendDiscoverySave _state { get; set; }
    public FriendDiscoverySave Save => _state;

    public FriendSearchPosition Position(string keyword, ByteString cursor)
    {
        if (cursor.Length == 0) return new(0, 0);

        var page = cursor.Length <= (int)EnmSizeLimit.MaxFriendSearchCursorLen && _state.Search?.Keyword == keyword ?
            _state.Search.Pages.FirstOrDefault(page => cursor.SequenceEqual(page.Token)) :
            null;
        return page is not null ? new(0, page.Offset) : new((int)EnmTextCode.EnmTextInvalidArgs, 0);
    }

    public bool BeginSearch(DateTimeOffset now)
    {
        if (now.ToUnixTimeMilliseconds() < _state.NextSearch) return false;

        _state = _state with { NextSearch = now.Add(searchCooldown).ToUnixTimeMilliseconds() };
        return true;
    }

    public ByteString FinishSearch(string keyword, int offset, bool more)
    {
        var pages = _state.Search?.Keyword == keyword ? _state.Search.Pages.ToList() : [];
        if (more && !pages.Any(page => page.Offset == offset)) pages.Add(new(offset, Guid.NewGuid().ToByteArray()));
        _state = _state with { Search = new(keyword, pages) };
        return more ? ByteString.CopyFrom(pages.Single(page => page.Offset == offset).Token.ToArray()) : ByteString.Empty;
    }

    public bool BeginRecommendations(DateTimeOffset now)
    {
        if (now.ToUnixTimeMilliseconds() < _state.NextRecommendation) return false;

        _state = _state with { NextRecommendation = now.Add(assets.RecommendationRefresh).ToUnixTimeMilliseconds() };
        return true;
    }

    public IReadOnlySet<ulong> RecentlyShown(DateTimeOffset now) => _state.Recommendations
        .Where(row => row.ShownAt > now.Subtract(assets.RecommendationRepeat).ToUnixTimeSeconds()).Select(row => row.RoleId).ToHashSet();

    public void RecordRecommendations(IEnumerable<ulong> roles, DateTimeOffset now)
    {
        var ids = roles.ToHashSet();
        var cutoff = now.Subtract(assets.RecommendationRepeat).ToUnixTimeSeconds();

        _state = _state with {
            Recommendations = _state.Recommendations.Where(row => row.ShownAt > cutoff && !ids.Contains(row.RoleId))
                .Concat(ids.Select(role => new FriendRecommendation(role, now.ToUnixTimeSeconds()))).OrderBy(row => row.RoleId).ToArray()
        };
    }

    public void Load(FriendDiscoverySave state)
    {
        var historyLimit = (assets.RecommendationRepeat / assets.RecommendationRefresh + 1) * assets.RecommendationCount;

        if (state.NextSearch < 0 || state.NextRecommendation < 0 || state.Recommendations.Count > historyLimit
            || state.Recommendations.Select(row => row.RoleId).Distinct().Count() != state.Recommendations.Count
            || state.Recommendations.Any(row => row.RoleId is 0 or > long.MaxValue || row.ShownAt < 0)
            || state.Search is {} search && (search.Keyword.Length == 0
                                             || search.Pages.Count > (int)EnmSizeLimit.MaxFriendSearchOffset /
                                             (int)EnmSizeLimit.MaxFriendSearchResultNum
                                             || search.Pages.Select(page => page.Offset).Distinct().Count() != search.Pages.Count
                                             || search.Pages.Any(page =>
                                                 page.Offset is <= 0 or >= (int)EnmSizeLimit.MaxFriendSearchOffset ||
                                                 page.Token.Count != CursorBytes)))
            throw new InvalidDataException("Invalid saved friend discovery state");

        _state = state;
        AcceptLoadedState();
    }
}
