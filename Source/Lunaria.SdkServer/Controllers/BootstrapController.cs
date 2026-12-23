using Lunaria.SdkServer.Wire;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Lunaria.SdkServer.Controllers;

[ApiController]
public sealed class BootstrapController(IOptions<SdkServerOptions> options) : ControllerBase
{
    private static readonly string[] Regions = ["CN", "NA"];

    private string BaseUrl => $"{Request.Scheme}://{Request.Host}{Request.PathBase}";

    [HttpGet("/query_client_url")]
    [HttpGet("/{branch}/{tag}/query_client_url")]
    public IActionResult ClientUrls()
    {
        var urls = new ClientServiceUrls {
            HotUpdateUrl = BaseUrl,
            ServerUrl = $"{BaseUrl}/server_info",
            AnnouncementUrl = $"{BaseUrl}/announcement",
            GachaRecordUrl = $"{BaseUrl}/gacha_record"
        };
        var world = new ClientWorld(options.Value.WorldId, options.Value.WorldName);
        var regions = Regions.ToDictionary(region => region, _ => new ClientRegionUrls(urls, [world]));

        return Ok(new BootstrapResponse<ClientUrlData> {
            Data = new ClientUrlData(options.Value.SkipHotupdate, "NA", regions)
        });
    }

    [HttpGet("/queryversionres")]
    [HttpGet("/{branch}/{tag}/queryversionres")]
    public IActionResult Version([FromQuery] string ver)
    {
        if (options.Value.SkipHotupdate)
        {
            // AuditNoDownload still validates the CDN address and both manifest arrays.
            return Ok(new BootstrapResponse<NoDownloadVersion[]> {
                Data = [new NoDownloadVersion { Version = ver, Address = $"{BaseUrl}/hotupdate/" }]
            });
        }

        var manifest = typeof(BootstrapController).Assembly
            .GetManifestResourceStream("Lunaria.SdkServer.queryversionres.json")
            ?? throw new InvalidOperationException("The embedded hotupdate manifest is missing.");
        return File(manifest, "application/json");
    }

    [HttpGet("/announcement")]
    [HttpGet("/{branch}/{tag}/announcement")]
    public IActionResult Announcements() => Ok(new { ret = new { data = Array.Empty<object>() } });
}
