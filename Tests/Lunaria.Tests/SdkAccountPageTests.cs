using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class SdkHttpTests
{
    [Fact]
    public async Task PlatformRegistrationReturnsTheClientHash()
    {
        using var browser = AccountBrowser();
        var page = await browser.GetStringAsync("/login-platform/index.html?app_id=local-test-app&initial_flow=email");
        Assert.Contains("action=\"/login-platform/register\"", page);
        Assert.Contains("value=\"local-test-app\"", page);
        var email = "new-platform-account@example.invalid";
        using var form = AccountForm(page, email, Password);
        using var response = await browser.PostAsync("/login-platform/register", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login-platform/index.html?app_id=local-test-app&account=new-platform-account%40example.invalid#/register-result",
            response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task PlatformPasswordResetReturnsTheClientHash()
    {
        const string newPassword = "updated-platform-password";
        using var browser = AccountBrowser();
        var page = await browser.GetStringAsync("/login-platform/index.html?app_id=local-test-app&initial_flow=email");
        Assert.Contains("action=\"/login-platform/reset-password\"", page);
        using var form = AccountForm(page, Email, newPassword);
        using var response = await browser.PostAsync("/login-platform/reset-password", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("#/reset-password-result", response.Headers.Location!.OriginalString);
        var login = await SendV3Async("/api/v3/safeLogin", Login(newPassword));
        Assert.Equal(0, login.Code);
    }

    private HttpClient AccountBrowser() => new(new HttpClientHandler { AllowAutoRedirect = false }) {
        BaseAddress = _http.BaseAddress
    };

    private static FormUrlEncodedContent AccountForm(string page, string email, string password)
    {
        var token = Regex.Match(page, "<input[^>]+name=\"__RequestVerificationToken\"[^>]+value=\"([^\"]+)\"");
        Assert.True(token.Success, "Account page did not provide an antiforgery token");
        return new FormUrlEncodedContent(new Dictionary<string, string> {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
            ["AppId"] = "local-test-app",
            ["Email"] = email,
            ["Password"] = password,
            ["ConfirmPassword"] = password
        });
    }
}
