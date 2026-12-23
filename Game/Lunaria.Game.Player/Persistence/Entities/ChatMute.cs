namespace Lunaria.Game.Player.Persistence.Entities;

public sealed class ChatMute
{
    public long RoleId { get; set; }
    public uint Reason { get; set; }
    public long EndTime { get; set; }
}
