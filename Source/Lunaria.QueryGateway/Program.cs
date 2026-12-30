using System.Net;
using System.Text.Json.Serialization;
using Lunaria.QueryGateway;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<QueryGatewayOptions>()
    .BindConfiguration("QueryGateway")
    .Validate(o => IPAddress.TryParse(o.ListenAddress, out _), "ListenAddress must be an IP address")
    .Validate(o => o.Port is > 0 and <= 65535, "Port must be a valid TCP port")
    .ValidateOnStart();

builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<QueryGatewayOptions>>().Value);
builder.Services.AddSingleton<InstanceRegistry>();
builder.Services.AddHostedService<GatewayCleanupService>();

builder.Services.ConfigureHttpJsonOptions(json => {
    json.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddControllers().AddJsonOptions(json => { json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()); });

var app = builder.Build();

app.MapControllers();

var options = app.Services.GetRequiredService<IOptions<QueryGatewayOptions>>().Value;
app.Urls.Clear();
var endpoint = new IPEndPoint(IPAddress.Parse(options.ListenAddress), options.Port);
app.Urls.Add($"http://{endpoint}");

app.Logger.LogInformation("query gateway listening on {Endpoint}", endpoint);
app.Run();
