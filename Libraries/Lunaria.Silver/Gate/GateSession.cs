using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Lunaria.Silver;

public sealed class GateSession : IDisposable
{
    private const int ConnectionIdLength = 8;
    private const int ReplayWindowBits = 64;
    private readonly GateCipher _tcpReceive;
    private readonly GateCipher _tcpSend;
    private readonly GateCipher _udpReceive;
    private readonly GateCipher _udpSend;
    private readonly object _udpSendLock = new();
    private ulong _nextTcpReceive;
    private ulong _nextTcpSend;
    private ulong _nextUdpSend;
    private ulong _udpHighWater;
    private ulong _udpSeen;

    public GateSession(GateKeys keys, ulong connectionId)
    {
        _tcpReceive = new GateCipher(keys.TcpReceive);
        _tcpSend = new GateCipher(keys.TcpSend);
        _udpReceive = new GateCipher(keys.UdpReceive);
        _udpSend = new GateCipher(keys.UdpSend);
        ConnectionId = connectionId;
    }

    public ulong ConnectionId { get; }

    public byte[] EncodeTcp(GateMessageType type, ReadOnlySpan<byte> plaintext)
    {
        if (_nextTcpSend == ulong.MaxValue) throw new IOException("gate TCP counter exhausted");
        var header = GatePacket.Header(type, plaintext.Length + GatePacket.CipherOverhead);
        var body = _tcpSend.Encrypt(_nextTcpSend, plaintext, header);
        _nextTcpSend++;
        return [.. header, .. body];
    }

    public byte[] DecodeTcp(Frame frame)
    {
        var header = GatePacket.Header((GateMessageType)frame.Type, frame.Payload.Length);
        var plaintext = _tcpReceive.Decrypt(frame.Payload, header);
        var counter = BinaryPrimitives.ReadUInt64LittleEndian(frame.Payload);
        if (counter != _nextTcpReceive || counter == ulong.MaxValue)
            throw new CryptographicException("gate TCP sequence mismatch");
        _nextTcpReceive++;
        return plaintext;
    }

    public byte[] EncodeUdp(GateMessageType type, ReadOnlySpan<byte> plaintext)
    {
        lock (_udpSendLock)
            return EncodeUdpLocked(type, plaintext);
    }

    private byte[] EncodeUdpLocked(GateMessageType type, ReadOnlySpan<byte> plaintext)
    {
        if (_nextUdpSend == ulong.MaxValue) throw new IOException("gate UDP counter exhausted");
        var header = new byte[ConnectionIdLength];
        BinaryPrimitives.WriteUInt64BigEndian(header, ConnectionId);
        var body = _udpSend.Encrypt(_nextUdpSend, [(byte)type, .. plaintext], header);
        _nextUdpSend++;
        return [.. header, .. body];
    }

    public byte[] DecodeUdp(ReadOnlySpan<byte> datagram)
    {
        if (datagram.Length < ConnectionIdLength + GatePacket.CipherOverhead + 1 ||
            BinaryPrimitives.ReadUInt64BigEndian(datagram) != ConnectionId)
            throw new CryptographicException("invalid gate UDP connection or length");
        var body = datagram[ConnectionIdLength..];
        var plaintext = _udpReceive.Decrypt(body, datagram[..ConnectionIdLength]);
        AcceptUdpCounter(BinaryPrimitives.ReadUInt64LittleEndian(body));
        if (plaintext[0] == 0) throw new CryptographicException("invalid gate UDP message type");
        return plaintext;
    }

    private void AcceptUdpCounter(ulong counter)
    {
        if (_udpSeen == 0)
        {
            _udpHighWater = counter;
            _udpSeen = 1;
            return;
        }
        if (counter > _udpHighWater)
        {
            var distance = counter - _udpHighWater;
            _udpSeen = distance >= ReplayWindowBits ? 1 : (_udpSeen << (int)distance) | 1;
            _udpHighWater = counter;
            return;
        }
        var age = _udpHighWater - counter;
        if (age >= ReplayWindowBits || (_udpSeen & (1UL << (int)age)) != 0)
            throw new CryptographicException("gate UDP replay rejected");
        _udpSeen |= 1UL << (int)age;
    }

    public void Dispose()
    {
        _tcpReceive.Dispose();
        _tcpSend.Dispose();
        _udpReceive.Dispose();
        _udpSend.Dispose();
    }
}
