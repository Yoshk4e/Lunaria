using System.Buffers.Binary;

namespace Lunaria.Silver;

public readonly record struct GateUdpHeartbeat(ulong ClientTimestampMs, ulong ServerTimestampMs)
{
    public const int Length = sizeof(ulong) * 2;

    public static GateUdpHeartbeat Decode(ReadOnlySpan<byte> body)
    {
        if (body.Length != Length)
            throw new ArgumentException("gate UDP heartbeat must contain two timestamps", nameof(body));

        return new GateUdpHeartbeat(
            BinaryPrimitives.ReadUInt64BigEndian(body),
            BinaryPrimitives.ReadUInt64BigEndian(body[sizeof(ulong)..]));
    }

    public byte[] Encode()
    {
        var body = new byte[Length];
        BinaryPrimitives.WriteUInt64BigEndian(body, ClientTimestampMs);
        BinaryPrimitives.WriteUInt64BigEndian(body.AsSpan(sizeof(ulong)), ServerTimestampMs);
        return body;
    }
}
