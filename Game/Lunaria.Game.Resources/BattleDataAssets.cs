using System.Globalization;
using Google.Protobuf;

namespace Lunaria.Game.Resources;

public sealed class BattleDataAssets
{
    // Files contain serialized P_SyncBattleDataSystem rows; framing and encryption are per request.
    public const int MaxResponseBytes = 60_000;
    private readonly Dictionary<uint, ByteString> _rows = [];
    private readonly BattleAttributeProfile? _defaultProfile;
    public int Count => _rows.Count;
    public bool HasDefaultProfile => _defaultProfile is not null;

    public BattleDataAssets(string directory)
    {
        if (!Directory.Exists(directory)) return;

        var profilePath = Path.Combine(directory, "default.json");
        if (File.Exists(profilePath)) _defaultProfile = BattleAttributeProfile.Load(profilePath);

        foreach (var path in Directory.EnumerateFiles(directory, "*.bin"))
        {
            if (!uint.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0)
                throw new ResourceException(path, "Battle payload filename must be its positive AttributeID");

            var bytes = File.ReadAllBytes(path);

            if (bytes.Length is 0 or > MaxResponseBytes || !_rows.TryAdd(id, ByteString.CopyFrom(bytes)))
                throw new ResourceException(path, "Empty, oversized or duplicate battle payload");
        }

        var rowsPath = Path.Combine(directory, "profiles.json");
        if (File.Exists(rowsPath))
            foreach (var (id, profile) in BattleAttributeProfile.LoadRows(rowsPath))
                _rows.TryAdd(id, profile.Serialize(id));
    }

    public ByteString? Get(uint id) => id == 0 ? null : _rows.GetValueOrDefault(id) ?? _defaultProfile?.Serialize(id);
}
