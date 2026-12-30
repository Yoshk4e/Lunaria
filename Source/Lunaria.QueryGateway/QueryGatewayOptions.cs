namespace Lunaria.QueryGateway;

public sealed class QueryGatewayOptions
{
    public string ListenAddress { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 10020;
    public int StaleTimeoutSeconds { get; set; } = 30;
}
