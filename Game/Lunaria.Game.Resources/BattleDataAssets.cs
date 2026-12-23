using System.Globalization;
using Google.Protobuf;

namespace Lunaria.Game.Resources;

public sealed class BattleDataAssets
{
    public const int MaxResponseBytes = 60_000;
    private readonly Dictionary<uint, ByteString> _rows = [];
    public int Count => _rows.Count;

    public BattleDataAssets(string directory)
    {
        if (!Directory.Exists(directory)) return;

        foreach (var path in Directory.EnumerateFiles(directory, "*.bin"))
        {
            if (!uint.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0)
                throw new ResourceException(path, "Battle payload filename must be its positive AttributeID");

            var bytes = File.ReadAllBytes(path);

            if (bytes.Length is 0 or > MaxResponseBytes || !_rows.TryAdd(id, ByteString.CopyFrom(bytes)))
                throw new ResourceException(path, "Empty, oversized or duplicate battle payload");
        }
    }

    public ByteString? Get(uint id) => _rows.GetValueOrDefault(id);
}
