using System.Buffers.Binary;

namespace Lunaria.Silver;

public static class GatePacket
{
    public const int HeaderLength = 5;
    public const int NonceLength = 12;
    public const int TagLength = 16;
    public const int CipherOverhead = NonceLength + TagLength;
    public const int MaxBodyLength = ushort.MaxValue + CipherOverhead;

    public static byte[] Header(GateMessageType type, int bodyLength)
    {
        if (type == 0 || bodyLength < 0 || bodyLength > MaxBodyLength)
            throw new IOException("invalid gate packet type or length");
        var header = new byte[HeaderLength];
        header[0] = (byte)type;
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(1), (uint)bodyLength);
        return header;
    }

    public static int? FrameLengthOf(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderLength) return null;
        var length = BinaryPrimitives.ReadUInt32BigEndian(bytes[1..]);
        if (bytes[0] == 0 || length > MaxBodyLength)
            throw new IOException("invalid gate packet type or length");
        return HeaderLength + (int)length;
    }

    public static byte[] Plaintext(GateMessageType type, ReadOnlySpan<byte> body) =>
        [.. Header(type, body.Length), .. body];
}
