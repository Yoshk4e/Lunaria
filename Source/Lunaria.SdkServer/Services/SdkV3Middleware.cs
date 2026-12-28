using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lunaria.SdkServer.Services;

public sealed class SdkV3Middleware(RequestDelegate next, ILogger<SdkV3Middleware> logger)
{
    private static readonly object SessionKey = new();
    public static SdkV3Session? SessionFor(HttpContext context) => context.Items[SessionKey] as SdkV3Session;

    public async Task InvokeAsync(HttpContext context, SdkServerIdentity identity)
    {
        if (!context.Request.Path.StartsWithSegments("/api/v3") &&
            !context.Request.Headers.ContainsKey("Lys-Client-Pub"))
        {
            await next(context);
            return;
        }

        SdkV3Session session;
        byte[] plaintext;
        try
        {
            session = identity.CreateSession(context.Request.Headers["Lys-Client-Pub"].ToString());
            try
            {
                plaintext = await DecryptBodyAsync(context.Request, session);
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        {
            logger.LogWarning("SDK v3 request rejected on {Path}: {Reason}", context.Request.Path, ex.Message);
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new { code = 3, message = "Invalid encrypted request", data = (string?)null });
            return;
        }

        logger.LogInformation("SDK v3 {Path} decrypted ({Bytes} bytes)", context.Request.Path, plaintext.Length);

        using (session)
        using (var requestBody = new MemoryStream(plaintext))
        using (var responseBody = new MemoryStream())
        {
            var originalRequest = context.Request.Body;
            var originalResponse = context.Response.Body;
            var originalContentType = context.Request.ContentType;
            var originalLength = context.Request.ContentLength;
            context.Items[SessionKey] = session;
            context.Request.Body = requestBody;
            context.Request.ContentType = "application/json";
            context.Request.ContentLength = plaintext.Length;
            context.Response.Body = responseBody;
            try
            {
                await next(context);
                context.Response.Body = originalResponse;
                await WriteResponseAsync(context, responseBody);
            }
            finally
            {
                context.Request.Body = originalRequest;
                context.Request.ContentType = originalContentType;
                context.Request.ContentLength = originalLength;
                context.Response.Body = originalResponse;
                context.Items.Remove(SessionKey);
                CryptographicOperations.ZeroMemory(plaintext);
            }
        }
    }

    private static async Task<byte[]> DecryptBodyAsync(HttpRequest request, SdkV3Session session)
    {
        using var body = new MemoryStream();
        await request.Body.CopyToAsync(body, request.HttpContext.RequestAborted);
        if (string.Equals(request.Headers["lys-request-base64encoded"], "false", StringComparison.OrdinalIgnoreCase))
            return session.Decrypt(body.ToArray());
        var ciphertext = Convert.FromBase64String(Encoding.UTF8.GetString(body.ToArray()));
        return session.Decrypt(ciphertext);
    }

    private static async Task WriteResponseAsync(HttpContext context, MemoryStream body)
    {
        body.Position = 0;
        if (body.Length == 0) return;
        var response = await JsonNode.ParseAsync(body, cancellationToken: context.RequestAborted) as JsonObject
            ?? throw new InvalidOperationException("SDK v3 response must be a JSON object");
        if (response.Remove("ret", out var encrypted)) response["data"] = encrypted;
        if (!response.ContainsKey("data")) response["data"] = null;
        context.Response.ContentLength = null;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(response.ToJsonString(), context.RequestAborted);
    }
}
