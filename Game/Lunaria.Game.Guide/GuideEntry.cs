using System.Text.Json.Serialization;

namespace Lunaria.Game.Guide;

public sealed record GuideEntry
{
    [JsonPropertyName("read")]
    public bool Read { get; init; }
}
