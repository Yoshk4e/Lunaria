using System.Net;
using Lunaria.Database;
using Lunaria.Game.Logging;
using Lunaria.GameServer.Logging;
using Lunaria.GameServer.Services;
using Lunaria.Game.Player.Auth;
using Lunaria.Game.Player.Persistence;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.GameServer;
using Lunaria.GameServer.Gateway;
using Lunaria.GameServer.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

if (args.Length > 0 && args[0] == "--validate-content")
{
    var directory = args.Length > 1 ? args[1] : "assets";
    var warnings = ContentValidator.Validate(directory);
    foreach (var warning in warnings) Console.WriteLine($"WARNING: {warning}");
    await new GameData(directory).StartAsync(CancellationToken.None);
    Console.WriteLine($"Content validation: {warnings.Count} warning(s). Warnings are advisory.");
    return;
}

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddProvider(new StylishConsoleLoggerProvider());

builder.Configuration
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables("LUNARIA_");

builder.Services
    .AddOptions<GameServerOptions>()
    .BindConfiguration("GameServer")
    .Validate(o => IPAddress.TryParse(o.ListenAddress, out _), "ListenAddress must be an IP address")
    .Validate(o => o.Port is > 0 and <= 65535, "Port must be a valid TCP port")
    .Validate(o => o.ScenePort is > 0 and <= 65535, "ScenePort must be a valid TCP port")
    .Validate(o => o.MaxPlayers > 0, "MaxPlayers must be positive")
    .Validate(o => o.MaxPendingHandshakes > 0, "MaxPendingHandshakes must be positive")
    .Validate(o => o.HandshakeTimeoutSeconds > 0, "HandshakeTimeoutSeconds must be positive")
    .Validate(o => o.ListenBacklog > 0, "ListenBacklog must be positive")
    .Validate(o => o.AcceptLoops > 0, "AcceptLoops must be positive")
    .Validate(o => o.SessionQueueDepth > 0, "SessionQueueDepth must be positive")
    .ValidateOnStart();

builder.Services.AddSingleton(sp => new GameData(
    sp.GetRequiredService<IOptions<GameServerOptions>>().Value.AssetsDir,
    sp.GetRequiredService<ILogger<GameData>>()));
builder.Services.AddHostedService(sp => sp.GetRequiredService<GameData>());

builder.Services.AddDbContextFactory<GameDbContext>((sp, dbOptions) => {
    var settings = sp.GetRequiredService<IOptions<GameServerOptions>>().Value;

    settings.Database.Configure(dbOptions, Environment.CurrentDirectory, typeof(GameServerOptions).Assembly.GetName().Name);
});

builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<GameServerOptions>>().Value);
builder.Services.AddSingleton<GameServerRuntime>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Router>();
builder.Services.AddSingleton<TrustAllAuthenticator>();
builder.Services.AddSingleton<IAuthenticator>(sp => sp.GetRequiredService<TrustAllAuthenticator>());
// Sessions bind their UDP channel in the runtime registry, so the UDP listener must route through that same instance.
builder.Services.AddSingleton(sp => sp.GetRequiredService<GameServerRuntime>().UdpSessions);
builder.Services.AddSingleton<UdpListenerService>();
builder.Services.AddSingleton<ConnectionGate>();
builder.Services.AddSingleton<GameServerMetrics>();
builder.Services.AddSingleton<ClientSession>();
builder.Services.AddSingleton<SessionClock>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SessionClock>());
builder.Services.AddSingleton<AccountRepository>();
builder.Services.AddSingleton<RoleRepository>();
builder.Services.AddSingleton<CharacterRepository>();
builder.Services.AddSingleton<MotiveRepository>();
builder.Services.AddSingleton<GuideRepository>();
builder.Services.AddSingleton<MailRepository>();
builder.Services.AddSingleton<RoleSaveRepository>();
builder.Services.AddSingleton<RoleStateStore>();
builder.Services.AddSingleton<ProfileRepository>();
builder.Services.AddSingleton<BattleLogRepository>();
builder.Services.AddSingleton<ChatRepository>();
builder.Services.AddSingleton<SocialRepository>();
builder.Services.AddSingleton<ChatService>();
builder.Services.AddSingleton<SocialViews>();
builder.Services.AddSingleton<FriendDiscoveryRepository>();
builder.Services.AddSingleton<FriendDiscoveryService>();
builder.Services.AddSingleton<RoleSessionService>();

builder.Services.AddHttpClient("gateway");
builder.Services.AddHostedService<BootstrapService>();
builder.Services.AddHostedService<GatewayRegistrationService>();

var host = builder.Build();
GameLog.Configure(host.Services.GetRequiredService<ILoggerFactory>());

await using (var db = await host.Services.GetRequiredService<IDbContextFactory<GameDbContext>>().CreateDbContextAsync())
{
    await db.InitializeDatabaseAsync();
    host.Services.GetRequiredService<ILogger<GameServerOptions>>()
        .LogInformation("game database ready ({Provider})", db.Database.ProviderName);
}

await host.RunAsync().ConfigureAwait(false);
