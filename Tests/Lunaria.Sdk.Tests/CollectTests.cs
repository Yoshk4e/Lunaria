using System.Net;
using System.Text;
using Xunit;

namespace Lunaria.Tests;

public sealed partial class SdkHttpTests
{
    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task CollectAcknowledgesWithoutAResponseBody(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/collect");
        if (method == "POST") request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await _http.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        Assert.Null(response.Content.Headers.ContentType);
    }
}
