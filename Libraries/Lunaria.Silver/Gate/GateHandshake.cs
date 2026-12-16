using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Lunaria.Silver;

public static class GateHandshake
{
    public const ushort Version = 1;
    public const int ClientHelloLength = 34;
    public const int ServerHelloLength = 48;
    public const int ClientFinishedLength = 17;
    public const int ServerFinishedLength = 20;
    private const byte FreshConnection = 1;

    public static async Task<EstablishedSession> EstablishAsync(
        FrameReader reader, Stream writer, ushort udpPort, CancellationToken cancellationToken)
    {
        var hello = await ReadExpectedAsync(reader, GateMessageType.ClientHello, cancellationToken);
        if (hello.Payload.Length != ClientHelloLength ||
            BinaryPrimitives.ReadUInt16BigEndian(hello.Payload) != Version)
            throw new IOException("invalid gate client hello");

        var privateKey = RandomNumberGenerator.GetBytes(GateKeys.KeyLength);
        var serverHello = new byte[ServerHelloLength];
        BinaryPrimitives.WriteUInt16BigEndian(serverHello, Version);
        var connectionId = BinaryPrimitives.ReadUInt64LittleEndian(RandomNumberGenerator.GetBytes(8));
        BinaryPrimitives.WriteUInt64BigEndian(serverHello.AsSpan(6), connectionId);
        BinaryPrimitives.WriteUInt16BigEndian(serverHello.AsSpan(14), udpPort);
        GateKeys.PublicKey(privateKey).CopyTo(serverHello, 16);
        GateKeys keys;
        try
        {
            keys = GateKeys.DeriveServer(privateKey, hello.Payload, serverHello);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateKey);
        }
        GateSession session;
        using (keys) session = new GateSession(keys, connectionId);
        try
        {
            await writer.WriteAsync(GatePacket.Plaintext(GateMessageType.ServerHello, serverHello), cancellationToken);
            var frame = await ReadExpectedAsync(reader, GateMessageType.ClientFinished, cancellationToken);
            var finished = session.DecodeTcp(frame);
            if (finished.Length != ClientFinishedLength || finished[0] != FreshConnection)
                throw new IOException("gate reconnect requires a fresh login; resume tokens are not supported");

            var reply = new byte[ServerFinishedLength];
            RandomNumberGenerator.Fill(reply.AsSpan(4));
            await writer.WriteAsync(session.EncodeTcp(GateMessageType.ServerFinished, reply), cancellationToken);
            return new EstablishedSession(null, connectionId, connectionId, udpPort) { Gate = session };
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    private static async Task<Frame> ReadExpectedAsync(
        FrameReader reader, GateMessageType type, CancellationToken cancellationToken)
    {
        var frame = await reader.NextFrameAsync(cancellationToken);
        if (frame is null || frame.Type != (byte)type)
            throw new IOException($"expected gate {type}, received {frame?.Type.ToString() ?? "EOF"}");
        return frame;
    }
}
