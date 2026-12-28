using Lunaria.SdkServer.Services;
using Lunaria.SdkServer.Wire;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Lunaria.SdkServer.Controllers;

[ApiController]
public sealed class StatusController(
    IHttpClientFactory httpClientFactory,
    IOptions<SdkServerOptions> options,
    QueueState queue,
    LastLoginTracker lastLogin,
    HotupdateStore hotupdate,
    ILogger<StatusController> logger
) : ControllerBase
{
    [HttpGet("/hotupdate/{**path}")]
    [HttpHead("/hotupdate/{**path}")]
    public IActionResult HotupdateFile(string? path)
    {
        var full = hotupdate.Resolve(path);

        if (full is null)
            return NotFound();

        return PhysicalFile(full, "application/octet-stream", enableRangeProcessing: true);
    }

    [HttpGet("/AddQueue")]
    [HttpGet("/{branch}/{tag}/AddQueue")]
    public IActionResult AddQueue()
    {
        var (index, indexoffset, waitMinutes, interval) = queue.NextPosition();

        return Ok(new QueueResponse {
            Statuscode = waitMinutes == 0 ? 0 : 1,
            Result = "success",
            Index = index,
            Indexoffset = indexoffset,
            Waitminutes = waitMinutes,
            TimeInterval = interval
        });
    }

    [HttpGet("/GetIndex")]
    [HttpGet("/{branch}/{tag}/GetIndex")]
    public IActionResult GetIndex()
    {
        var (index, indexoffset, waitMinutes, interval) = queue.CurrentPosition();

        return Ok(new QueueResponse {
            Statuscode = 0,
            Result = "success",
            Index = index,
            Indexoffset = indexoffset,
            Waitminutes = waitMinutes,
            TimeInterval = interval
        });
    }

    [HttpGet("/CleanPlayer")]
    [HttpGet("/{branch}/{tag}/CleanPlayer")]
    public IActionResult CleanPlayer() =>
        Ok(new QueueResponse {
            Statuscode = 0,
            Result = "success",
            Index = 0,
            Indexoffset = 0,
            Waitminutes = 0,
            TimeInterval = 5
        });

    [HttpGet("/collect")]
    [HttpPost("/collect")]
    public IActionResult Collect() => NoContent();

    [HttpPost("/logservice/v4")]
    [HttpPost("/crash/crashreport/v2")]
    public IActionResult SdkTelemetry() => NoContent();

    [HttpGet("/server_info")]
    [HttpGet("/{branch}/{tag}/server_info")]
    public async Task<IActionResult> ServerInfo(string? branch = null, string? tag = null)
    {
        var gatewayUrl = options.Value.GatewayUrl.TrimEnd('/');
        List<GatewayInstance> instances = [];

        try
        {
            using var client = httpClientFactory.CreateClient("gateway");

            instances = await client.GetFromJsonAsync<List<GatewayInstance>>($"{gatewayUrl}/instances")
                        ?? [];
        }
        catch (Exception ex)
        {
            logger.LogInformation("failed to fetch instances from gateway: {Message}", ex.Message);
        }

        logger.LogInformation("server info response from gateway: {Count} entries", instances.Count);

        var resolvedBranch = string.IsNullOrWhiteSpace(branch) ? "1.0" : branch;
        var resolvedTag = string.IsNullOrWhiteSpace(tag) ? "Release" : tag;

        var serverInfo = instances.Select(inst => {
            var addrs = inst.Addrs.Count == 0 ?
                [new ServerAddr { Ip = inst.Ip, Port = inst.Port }] :
                inst.Addrs.Select(a => new ServerAddr { Ip = a.Ip, Port = a.Port }).ToList();

            return new ServerInfoEntry {
                Id = options.Value.WorldId,
                WorldId = options.Value.WorldId,
                Name = options.Value.WorldName,
                Addr = new ServerAddr { Ip = inst.Ip, Port = inst.Port },
                Addrs = addrs,
                Branch = resolvedBranch,
                Private = 0,
                Tag = resolvedTag,
                Status = inst.State is "Ready" or "Allocated" ? 1 : 0
            };
        }).ToList();

        var lastAccount = lastLogin.Email;
        var isPhone = !string.IsNullOrEmpty(lastAccount) && !lastAccount.Contains('@');

        return Ok(new ServerInfoResponse {
            Code = 200,
            ErrorMsg = "",
            ServerInfo = serverInfo,
            AuthInfo = new AuthInfo {
                Phone = isPhone ? lastAccount : "",
                Mail = isPhone ? "" : lastAccount
            }
        });
    }

    // ReSharper disable PropertyCanBeMadeGetOnly.Global
    // ReSharper disable PropertyCanBeMadeGetOnly.Local

    /// <summary>
    /// Keep setters for JSON deserialization. Empty state or IP values cause maintenance status or an invalid host.
    /// </summary>
    private sealed record GatewayInstance
    {
        public string Id { get; init; } = "";
        public string Region { get; init; } = "";
        public string Ip { get; init; } = "";
        public int Port { get; init; }
        public List<GatewayAddr> Addrs { get; init; } = [];
        public string State { get; init; } = "";
        public int PlayerCount { get; init; }
        public int MaxPlayers { get; init; }
    }

    private sealed record GatewayAddr
    {
        public string Ip { get; init; } = "";
        public int Port { get; init; }
    }

    // ReSharper restore PropertyCanBeMadeGetOnly.Local
    // ReSharper restore PropertyCanBeMadeGetOnly.Global
}
