using System.Text;
using System.Text.Json;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class SdkHttpTests
{
    [Fact]
    public async Task LocalizationVersionUsesTheV3SessionEnvelope()
    {
        var reply = await SendV3Async("/api/v3/localization/getCurrentVersion", new {
            appId = "silver",
            platform = "windows_release",
            clientType = "pc",
            clientIp = "127.0.0.1"
        });

        Assert.Equal(0, reply.Code);
        using var payload = JsonDocument.Parse(reply.Plaintext!);
        Assert.Equal("silver", payload.RootElement.GetProperty("appId").GetString());
        Assert.Equal("pc", payload.RootElement.GetProperty("clientType").GetString());
        Assert.Equal("v20261210009", payload.RootElement.GetProperty("version").GetString());
    }

    [Fact]
    public async Task DynamicConfigAcknowledgesTheNativeSdkRequest()
    {
        using var response = await _http.PostAsync(
            "/api/dynamicDcConfig/getDynamicDcConfig",
            new StringContent("appId=silver&configVersion=0&platform=windows_release", Encoding.UTF8,
                "application/x-www-form-urlencoded"));

        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(0, payload.RootElement.GetProperty("code").GetInt32());
        Assert.Equal(JsonValueKind.Null, payload.RootElement.GetProperty("ret").ValueKind);
    }

    [Theory]
    [InlineData("/query_quality_device")]
    [InlineData("/1.0/Release/query_quality_device")]
    public async Task QualityDeviceReturnsAnEmptySuccessfulConfig(string path)
    {
        using var response = await _http.GetAsync(path);
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("OK", payload.RootElement.GetProperty("ReqResult").GetString());
        Assert.Equal(JsonValueKind.Object, payload.RootElement.GetProperty("Data").ValueKind);
    }

    [Fact]
    public async Task NativeTelemetryIsAcknowledgedWithoutAResponseBody()
    {
        using var response = await _http.PostAsync("/logservice/v4", new StringContent("{}"));
        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task PhoneLoginAcceptsTheLocalSmsCode()
    {
        var reply = await SendV3Async("/api/v3/safeLogin", new {
            platform = "pc",
            channelName = "phone",
            subChannelName = "sms",
            appId = "local-test-app",
            serverNode = "CN",
            udid = "local-phone-device",
            phone = "+8618888888888",
            code = "1111",
            account = "+8618888888888",
            extraParams = ""
        });

        Assert.Equal(0, reply.Code);
        using var payload = JsonDocument.Parse(reply.Plaintext!);
        Assert.Equal("+8618888888888", payload.RootElement.GetProperty("unionid").GetString());
    }

    [Fact]
    public async Task WebLoginAcceptsTheNativePhonePayload()
    {
        const string phone = "86-18888888888";
        var reply = await SendV3Async("/v3/api/v3/webLogin", new {
            platform = "pc",
            channelName = "mobile",
            appId = "local-test-app",
            serverNode = "CN",
            udid = "local-phone-device",
            phone,
            code = "1111",
            account = phone,
            extraParams = JsonSerializer.Serialize(new {
                account = phone,
                code = "1111",
                sub_channel = "web2",
                jssdkPlatform = "windows_release"
            })
        });

        Assert.Equal(0, reply.Code);
        using var payload = JsonDocument.Parse(reply.Plaintext!);
        Assert.Equal("+8618888888888", payload.RootElement.GetProperty("unionid").GetString());
        Assert.Equal("web2", payload.RootElement.GetProperty("subChannelName").GetString());
    }

    [Theory]
    [InlineData("/api/v3/safeCode")]
    [InlineData("/v3/api/v3/safeCode")]
    [InlineData("/v3/api/v3/safeCode2")]
    public async Task SafeCodeAcknowledgesTheNativePhoneRequest(string path)
    {
        var reply = await SendV3Async(path, new {
            appId = "local-test-app",
            platform = "pc",
            phone = "86-18888888888"
        });

        Assert.Equal(0, reply.Code);
        using var payload = JsonDocument.Parse(reply.Plaintext!);
        Assert.Equal(4, payload.RootElement.GetProperty("codeLength").GetInt32());
        Assert.Equal(60, payload.RootElement.GetProperty("coolDownSeconds").GetInt32());
    }

    [Fact]
    public async Task PhoneLoginAcceptsExtraParamsOnlyPayload()
    {
        const string phone = "86-18888888888";
        var reply = await SendV3Async("/api/v3/safeLogin", new {
            platform = "pc",
            channelName = "mobile",
            subChannelName = "",
            appId = "local-test-app",
            serverNode = "CN",
            udid = "local-phone-device",
            extraParams = JsonSerializer.Serialize(new {
                account = phone,
                code = "1234",
                sub_channel = "sms"
            })
        });

        Assert.Equal(0, reply.Code);
        using var payload = JsonDocument.Parse(reply.Plaintext!);
        Assert.Equal("+8618888888888", payload.RootElement.GetProperty("unionid").GetString());
        Assert.Equal("sms", payload.RootElement.GetProperty("subChannelName").GetString());
    }
}
