namespace Lunaria.GameServer.Net;


public abstract record PlayerNotification
{
    public static PlayerNotification TakeOver { get; } = new TakeOverRequest();
    private sealed record TakeOverRequest : PlayerNotification;
    public sealed record Message(long RoleId, Google.Protobuf.IMessage Body) : PlayerNotification;
}
