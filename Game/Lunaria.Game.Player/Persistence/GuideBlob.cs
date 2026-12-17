using System.Text.Json.Serialization;
using Lunaria.Game.Guide;

namespace Lunaria.Game.Player.Persistence;

public sealed record GuideBlob
{
    [JsonPropertyName("entries")]
    public Dictionary<uint, GuideEntry> Entries { get; init; } = [];
}
