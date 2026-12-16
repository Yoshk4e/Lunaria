using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lunaria.SdkServer.Services;
using Lunaria.SdkServer.Wire;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Lunaria.Tests;

public sealed class SdkCryptoTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lunaria-sdk-tests", Guid.NewGuid().ToString("N"));
    private readonly SdkServerIdentity _identity;

    public SdkCryptoTests()
    {
        _identity = new SdkServerIdentity(Path.Combine(_directory, "server.pem"));
    }

    [Fact]
    public void ServerIdentitySurvivesRestart()
    {
        using var reopened = new SdkServerIdentity(_identity.PrivateKeyPath);
        Assert.Equal(_identity.PublicKey, reopened.PublicKey);
        Assert.Equal(_identity.PublicKey, File.ReadAllText(_identity.PublicKeyPath));
    }

    [Fact]
    public void AgreementMatchesRawEcdhSha256()
    {
        using var client = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var serverPublic = ECDiffieHellman.Create();
        serverPublic.ImportSubjectPublicKeyInfo(Convert.FromBase64String(_identity.PublicKey), out _);
        var raw = client.DeriveRawSecretAgreement(serverPublic.PublicKey);
        using var reference = new SdkV3Session(SHA256.HashData(raw));
        using var session = _identity.CreateSession(Convert.ToBase64String(client.ExportSubjectPublicKeyInfo()));
        Assert.Equal("{\"value\":42}", session.Decrypt(reference.Encrypt("{\"value\":42}")));
        Assert.Equal("response", reference.Decrypt(session.Encrypt("response")));
    }

    [Fact]
    public void CipherRejectsModifiedTag()
    {
        using var cipher = new SdkV3Session(new byte[32]);
        var blob = Convert.FromBase64String(cipher.Encrypt("request"));
        blob[^1] ^= 1;
        Assert.Throws<AuthenticationTagMismatchException>(() => cipher.Decrypt(blob));
    }

    [Fact]
    public void ResponsesUseFreshNonces()
    {
        using var cipher = new SdkV3Session(new byte[32]);
        var first = Convert.FromBase64String(cipher.Encrypt("same"));
        var second = Convert.FromBase64String(cipher.Encrypt("same"));
        Assert.NotEqual(first[..SdkV3Session.NonceLength], second[..SdkV3Session.NonceLength]);
    }

    [Fact]
    public void RejectsWrongCurve()
    {
        using var client = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP384);
        Assert.Throws<CryptographicException>(() =>
            _identity.CreateSession(Convert.ToBase64String(client.ExportSubjectPublicKeyInfo())));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public void SessionRejectsShorterAesKeys(int length)
    {
        Assert.Throws<ArgumentException>(() => new SdkV3Session(new byte[length]));
    }

    [Fact]
    public async Task MiddlewareUsesRequestKeyForResponse()
    {
        using var client = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var cipher = ClientCipher(client);
        var context = Request(client, Encoding.UTF8.GetBytes(cipher.Encrypt("{\"account\":\"test\"}")));
        var middleware = new SdkV3Middleware(async ctx => {
            using var reader = new StreamReader(ctx.Request.Body, leaveOpen: true);
            Assert.Equal("{\"account\":\"test\"}", await reader.ReadToEndAsync());
            var crypto = new SdkCrypto(SdkV3Middleware.SessionFor(ctx));
            await ctx.Response.WriteAsJsonAsync(new SafeLoginResponse(0, "", crypto.Encrypt("{\"sdkUid\":\"123\"}")));
        }, NullLogger<SdkV3Middleware>.Instance);
        await middleware.InvokeAsync(context, _identity);
        var response = JsonDocument.Parse(((MemoryStream)context.Response.Body).ToArray()).RootElement;
        Assert.Equal(0, response.GetProperty("code").GetInt32());
        Assert.False(response.TryGetProperty("ret", out _));
        Assert.Equal("{\"sdkUid\":\"123\"}", cipher.Decrypt(response.GetProperty("data").GetString()!));
        Assert.Null(SdkV3Middleware.SessionFor(context));
    }

    [Fact]
    public async Task MiddlewareAcceptsBinaryCiphertext()
    {
        using var client = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var cipher = ClientCipher(client);
        var context = Request(client, Convert.FromBase64String(cipher.Encrypt("{\"test\":true}")));
        context.Request.Headers["lys-request-base64encoded"] = "false";
        var middleware = new SdkV3Middleware(async ctx => {
            using var reader = new StreamReader(ctx.Request.Body, leaveOpen: true);
            Assert.Equal("{\"test\":true}", await reader.ReadToEndAsync());
            await ctx.Response.WriteAsJsonAsync(new { code = 0 });
        }, NullLogger<SdkV3Middleware>.Instance);
        await middleware.InvokeAsync(context, _identity);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task MissingPublicKeyRejectsV3Request()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v3/safeLogin";
        context.Response.Body = new MemoryStream();
        var called = false;
        var middleware = new SdkV3Middleware(_ => {
            called = true;
            return Task.CompletedTask;
        }, NullLogger<SdkV3Middleware>.Instance);
        await middleware.InvokeAsync(context, _identity);
        Assert.False(called);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public void LegacyCbcRemainsAvailable()
    {
        var crypto = new SdkCrypto();
        const string plaintext = "{\"legacy\":true}";
        Assert.Equal(plaintext, crypto.Decrypt(crypto.Encrypt(plaintext)));
    }

    private SdkV3Session ClientCipher(ECDiffieHellman client)
    {
        using var server = ECDiffieHellman.Create();
        server.ImportSubjectPublicKeyInfo(Convert.FromBase64String(_identity.PublicKey), out _);
        return new SdkV3Session(client.DeriveKeyFromHash(server.PublicKey, HashAlgorithmName.SHA256));
    }

    private static DefaultHttpContext Request(ECDiffieHellman client, byte[] body)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v3/safeLogin";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(body);
        context.Request.Headers["Lys-Client-Pub"] = Convert.ToBase64String(client.ExportSubjectPublicKeyInfo());
        context.Request.Headers["lys-request-base64encoded"] = "true";
        context.Response.Body = new MemoryStream();
        return context;
    }

    public void Dispose()
    {
        _identity.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
