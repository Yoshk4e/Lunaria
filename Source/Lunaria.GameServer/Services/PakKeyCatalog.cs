using System.Globalization;
using System.Text.Json;
using Google.Protobuf;
using Msg;

namespace Lunaria.GameServer.Services;

public sealed class PakKeyCatalog
{
    private const int KeyBytes = 32;
    private const int KeysPerNotification = 200;
    private readonly CSPakKeyQuery? _identity;
    private readonly PakKey[] _keys;

    private PakKeyCatalog(CSPakKeyQuery? identity, PakKey[] keys)
    {
        _identity = identity;
        _keys = keys;
    }

    public static PakKeyCatalog Load(string path)
    {
        if (!File.Exists(path)) return new PakKeyCatalog(null, []);

        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = document.RootElement;
        var metadata = root.GetProperty("identity");
        var identity = new CSPakKeyQuery {
            Env = ByteString.CopyFromUtf8(metadata.GetProperty("env").GetString() ?? ""),
            Plat = ByteString.CopyFromUtf8(metadata.GetProperty("plat").GetString() ?? ""),
            Region = ByteString.CopyFromUtf8(metadata.GetProperty("region").GetString() ?? ""),
            Version = ByteString.CopyFromUtf8(metadata.GetProperty("version").GetString() ?? ""),
            Platform = ByteString.CopyFromUtf8(metadata.GetProperty("platform").GetString() ?? "")
        };
        var fields = new[] { identity.Env, identity.Plat, identity.Region, identity.Version, identity.Platform };
        if (fields.Any(field => field.IsEmpty))
            throw new InvalidDataException("PAK key catalog identity is incomplete");

        var keys = new Dictionary<int, PakKey>();
        Span<byte> decoded = stackalloc byte[KeyBytes];
        foreach (var property in root.GetProperty("keys").EnumerateObject())
        {
            if (!int.TryParse(property.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                throw new InvalidDataException("PAK key catalog contains an invalid package ID");
            var text = property.Value.GetString();
            if (text is null || !Convert.TryFromBase64String(text, decoded, out var length) || length != KeyBytes)
                throw new InvalidDataException($"PAK key catalog contains an invalid key for ID {id}");
            if (!keys.TryAdd(id, new PakKey { Id = id, Key = ByteString.CopyFromUtf8(text) }))
                throw new InvalidDataException($"PAK key catalog contains duplicate ID {id}");
        }
        return new PakKeyCatalog(identity, keys.Values.ToArray());
    }

    public IEnumerable<SCPakKeyNtf> Query(CSPakKeyQuery request)
    {
        if (_identity is not null && !_identity.Equals(request))
        {
            yield return new SCPakKeyNtf {
                Result = (int)EnmTextCode.EnmTextAccLoginVersionNotMatch, IsFinished = true
            };
            yield break;
        }
        if (_keys.Length == 0)
        {
            yield return new SCPakKeyNtf { Result = 0, IsFinished = true };
            yield break;
        }
        var sent = 0;
        foreach (var batch in _keys.Chunk(KeysPerNotification))
        {
            sent += batch.Length;
            yield return new SCPakKeyNtf {
                Result = 0, IsFinished = sent == _keys.Length,
                PakKeys = { batch.Select(key => key.Clone()) }
            };
        }
    }
}
