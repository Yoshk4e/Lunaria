using System.Text.Json.Serialization;

namespace Lunaria.Game.Player.Managers;

public sealed record AchievementState(
    [property: JsonPropertyName("id")] uint Id,
    [property: JsonPropertyName("progress")] ulong Progress,
    [property: JsonPropertyName("finish_time")] ulong FinishTime,
    [property: JsonPropertyName("is_rewarded")] bool IsRewarded);

public sealed record AchievementGroupState(
    [property: JsonPropertyName("id")] uint Id,
    [property: JsonPropertyName("finish_time")] ulong FinishTime,
    [property: JsonPropertyName("is_rewarded")] bool IsRewarded);

public sealed record AchievementSave(
    [property: JsonPropertyName("achievements")] IReadOnlyList<AchievementState> Achievements,
    [property: JsonPropertyName("groups")] IReadOnlyList<AchievementGroupState> Groups);
