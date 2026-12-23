using System.Text.Json;

namespace Lunaria.Game.Player.Persistence.Saves;

/// <summary>Payload migrations are independent of database schema migrations.</summary>
internal static class RoleSaveMigrations
{
    public const int CurrentVersion = 32;

    public static void CheckVersion(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("Expected a role save object.");

        var version = 0;

        if (root.TryGetProperty("schema_version", out var value)
            && (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out version)))
            throw new JsonException("Invalid role save version.");

        if (version != CurrentVersion)
            throw new InvalidDataException($"Unsupported role save version {version}; this server requires {CurrentVersion}.");
    }

    public static RoleSaveDocument Read(string json)
    {
        // Inspect the version before deserializing fields whose shape may change in a future format.
        CheckVersion(json);

        return JsonSerializer.Deserialize<RoleSaveDocument>(json, SaveJson.Options)
               ?? throw new JsonException("Empty role save.");
    }
}
