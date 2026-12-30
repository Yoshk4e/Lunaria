using System.Text.Json;
using Lunaria.SdkServer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class SdkHttpTests
{
    [Theory]
    [InlineData("/query_client_url", "/queryversionres")]
    [InlineData("/1.0/Release/query_client_url", "/1.0/Release/queryversionres")]
    public async Task BootstrapAndVersionAgreeOnNoDownloadMode(string bootstrapPath, string versionPath)
    {
        _app.Services.GetRequiredService<IOptions<SdkServerOptions>>().Value.SkipHotupdate = true;
        using var bootstrap = await _http.GetAsync(bootstrapPath);
        bootstrap.EnsureSuccessStatusCode();
        using var bootstrapJson = JsonDocument.Parse(await bootstrap.Content.ReadAsStringAsync());
        var settings = bootstrapJson.RootElement.GetProperty("Data");
        Assert.True(settings.GetProperty("audit").GetBoolean());
        var region = settings.GetProperty("area").GetString()!;
        Assert.True(settings.GetProperty("urls").TryGetProperty(region, out _));

        using var version = await _http.GetAsync(versionPath + "?ver=1.0.1.0");
        version.EnsureSuccessStatusCode();
        using var versionJson = JsonDocument.Parse(await version.Content.ReadAsStringAsync());
        var resource = Assert.Single(versionJson.RootElement.GetProperty("Data").EnumerateArray());
        Assert.Equal("1.0.1.0", resource.GetProperty("ver").GetString());
        Assert.True(resource.GetProperty("audit").GetBoolean());
        Assert.False(resource.GetProperty("hot_update").GetBoolean());
        Assert.Empty(resource.GetProperty("fileinfo").EnumerateArray());
        Assert.Empty(resource.GetProperty("zipinfo").EnumerateArray());
    }

    [Theory]
    [InlineData("/query_client_url", "/queryversionres")]
    [InlineData("/1.0/Release/query_client_url", "/1.0/Release/queryversionres")]
    public async Task HotupdateServesEmbeddedManifest(string bootstrapPath, string versionPath)
    {
        var options = _app.Services.GetRequiredService<IOptions<SdkServerOptions>>().Value;
        Assert.False(options.SkipHotupdate);
        using var bootstrap = await _http.GetAsync(bootstrapPath);
        bootstrap.EnsureSuccessStatusCode();
        using var bootstrapJson = JsonDocument.Parse(await bootstrap.Content.ReadAsStringAsync());
        Assert.False(bootstrapJson.RootElement.GetProperty("Data").GetProperty("audit").GetBoolean());
        using var version = await _http.GetAsync(versionPath + "?ver=1.0.1.0");
        version.EnsureSuccessStatusCode();
        Assert.Equal("application/json", version.Content.Headers.ContentType?.MediaType);
        using var versionJson = JsonDocument.Parse(await version.Content.ReadAsStringAsync());
        Assert.Equal("OK", versionJson.RootElement.GetProperty("ReqResult").GetString());
        var resource = Assert.Single(versionJson.RootElement.GetProperty("Data").EnumerateArray());
        Assert.Equal("1.0.1.16", resource.GetProperty("ver").GetString());
        Assert.True(resource.GetProperty("hot_update").GetBoolean());
        Assert.False(resource.GetProperty("audit").GetBoolean());
        Assert.Equal(2550, resource.GetProperty("fileinfo").GetArrayLength());
        Assert.Equal(126, resource.GetProperty("zipinfo").GetArrayLength());
    }

    [Theory]
    [InlineData("glb_release")]
    [InlineData("cn_release")]
    public async Task HotupdateServesTheConfiguredManifest(string region)
    {
        const string manifest = """{"ReqResult":"OK","Data":[{"ver":"1.0.1.21"}]}""";
        var path = Path.Combine(_directory, "manifest.json");
        await File.WriteAllTextAsync(path, manifest);
        _app.Services.GetRequiredService<IOptions<SdkServerOptions>>().Value.HotupdateManifestPath = path;

        using var version = await _http.GetAsync($"/1.0/Release/queryversionres?ver=1.0.1.21&region={region}");

        version.EnsureSuccessStatusCode();
        Assert.Equal("application/json", version.Content.Headers.ContentType?.MediaType);
        Assert.Equal(manifest, await version.Content.ReadAsStringAsync());
    }
}
