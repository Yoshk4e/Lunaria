using System.Globalization;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Resources;

public sealed class FriendAssets
{
    public int MaxFriends { get; }
    public int MaxApplications { get; }
    public int MaxBlacklist { get; }
    public int RemarkLength { get; }
    public long ApplicationLifetime { get; }
    public int RecommendationCount { get; }
    public TimeSpan RecommendationRefresh { get; }
    public TimeSpan RecommendationRepeat { get; }
    public int SearchKeywordLength { get; }

    internal FriendAssets(GameData assets)
    {
        var constants =
            assets.PFriendConstConfig.Values.ToDictionary(row => row.Key, row => int.Parse(row.Value, CultureInfo.InvariantCulture));
        MaxFriends = constants[FriendConstant.MaxFriendCount];
        MaxApplications = constants[FriendConstant.MaxFriendApplyCount];
        MaxBlacklist = constants[FriendConstant.MaxBlacklistCount];
        RemarkLength = constants[FriendConstant.RemarkNameLength];
        ApplicationLifetime = constants[FriendConstant.FriendApplyExpireDuration];
        RecommendationCount = constants[FriendConstant.RecommendFriendCount];
        RecommendationRefresh = TimeSpan.FromSeconds(constants[FriendConstant.RecommendRefreshCD]);
        RecommendationRepeat = TimeSpan.FromSeconds(constants[FriendConstant.RecommendRepeatCD]);
        SearchKeywordLength = constants[FriendConstant.SearchFriendKeywordLength];

        if (MaxFriends is <= 0 or > (int)EnmSizeLimit.MaxFriendNum || MaxApplications is <= 0 or > (int)EnmSizeLimit.MaxFriendApplyNum
                                                                   || MaxBlacklist is <= 0 or > (int)EnmSizeLimit.MaxFriendBlacklistNum ||
                                                                   RemarkLength <= 0 || ApplicationLifetime <= 0
                                                                   || RecommendationCount is <= 0
                                                                       or > (int)EnmSizeLimit.MaxFriendRecommendNum ||
                                                                   RecommendationRefresh <= TimeSpan.Zero
                                                                   || RecommendationRepeat < RecommendationRefresh || SearchKeywordLength <= 0)
            throw new ResourceException("P_FriendConstConfig", "Invalid friendship limits");
    }
}
