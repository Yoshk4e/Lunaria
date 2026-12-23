using System.Globalization;
using System.Text.Json;
using Google.Protobuf;
using Lunaria.GameServer.Services;
using Msg;
using Xunit;

namespace Lunaria.Tests;

public sealed class PakKeyCatalogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"lunaria-pak-keys-{Guid.NewGuid():N}");
    private readonly CSPakKeyQuery _identity = new() {
        Env = ByteString.CopyFromUtf8("test"), Plat = ByteString.CopyFromUtf8("Win64"),
        Region = ByteString.CopyFromUtf8("local"), Version = ByteString.CopyFromUtf8("test-version"),
        Platform = ByteString.CopyFromUtf8("windows")
    };

    private string WriteCatalog(int count, string? key = null)
    {
        Directory.CreateDirectory(_directory);
        var keys = Enumerable.Range(0, count).ToDictionary(
            id => id.ToString(CultureInfo.InvariantCulture),
            _ => key ?? Convert.ToBase64String(new byte[32]));
        var identity = new {
            env = _identity.Env.ToStringUtf8(),
            plat = _identity.Plat.ToStringUtf8(),
            region = _identity.Region.ToStringUtf8(),
            version = _identity.Version.ToStringUtf8(),
            platform = _identity.Platform.ToStringUtf8()
        };
        var path = Path.Combine(_directory, "pak-keys.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new { identity, keys }));
        return path;
    }

    [Fact]
    public void Query_SplitsCompletedNotifications()
    {
        var catalog = PakKeyCatalog.Load(WriteCatalog(201));
        var replies = catalog.Query(_identity).ToArray();
        Assert.Equal(new[] { 200, 1 }, replies.Select(reply => reply.PakKeys.Count));
        Assert.False(replies[0].IsFinished);
        Assert.True(replies[1].IsFinished);
        Assert.All(replies, reply => Assert.Equal(0, reply.Result));
        var entries = replies.SelectMany(reply => reply.PakKeys).ToArray();
        Assert.Equal(Enumerable.Range(0, 201), entries.Select(entry => entry.Id));
        Assert.All(entries, entry => Assert.Equal(Convert.ToBase64String(new byte[32]), entry.Key.ToStringUtf8()));
    }

    [Fact]
    public void Query_RejectsAnotherVersion()
    {
        var catalog = PakKeyCatalog.Load(WriteCatalog(1));
        var request = _identity.Clone();
        request.Version = ByteString.CopyFromUtf8("other-version");
        var reply = Assert.Single(catalog.Query(request));
        Assert.Equal((int)EnmTextCode.EnmTextAccLoginVersionNotMatch, reply.Result);
        Assert.True(reply.IsFinished);
        Assert.Empty(reply.PakKeys);
    }

    [Fact]
    public void Query_ReturnsIndependentMessages()
    {
        var catalog = PakKeyCatalog.Load(WriteCatalog(1));
        Assert.Single(catalog.Query(_identity)).PakKeys[0].Key = ByteString.Empty;
        Assert.False(Assert.Single(catalog.Query(_identity)).PakKeys[0].Key.IsEmpty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    [InlineData(33)]
    public void Load_RejectsInvalidKeyLength(int length)
    {
        var path = WriteCatalog(1, Convert.ToBase64String(new byte[length]));
        Assert.Throws<InvalidDataException>(() => PakKeyCatalog.Load(path));
    }

    [Fact]
    public void MissingCatalog_CompletesEmptyQuery()
    {
        var catalog = PakKeyCatalog.Load(Path.Combine(_directory, "missing.json"));
        var reply = Assert.Single(catalog.Query(_identity));
        Assert.Equal(0, reply.Result);
        Assert.True(reply.IsFinished);
        Assert.Empty(reply.PakKeys);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
