namespace Lunaria.Game.Player.Persistence.Entities;

public sealed class BattleLogSegment
{
    public long RoleId { get; set; }
    public ulong BattleUid { get; set; }
    public uint SegmentId { get; set; }
    public uint EndFrame { get; set; }
    public bool Final { get; set; }
    public byte[] Payload { get; set; } = [];
    public DateTime ReceivedAt { get; set; }
}
