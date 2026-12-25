using System.Diagnostics;
using System.Buffers.Binary;

namespace Lunaria.Silver;


public sealed class SessionCodec
{
    public const int GateHeartbeatLength = sizeof(long) + sizeof(uint);
    private readonly SeqAllocator _seq;
    private readonly AesSession? _aes;
    private readonly long _startedAtTimestamp = Stopwatch.GetTimestamp();

    public SessionCodec(AesSession aes)
        : this(aes, nextSeq: 4)
    { }

    public SessionCodec(AesSession aes, uint nextSeq)
    {
        _aes = aes;
        _seq = new SeqAllocator(nextSeq);
    }

    public SessionCodec(EstablishedSession established)
    {
        _aes = established.Aes;
        Gate = established.Gate;
        _seq = new SeqAllocator(4);
    }

    public GateSession? Gate { get; }
    public AesSession Aes => _aes ?? throw new InvalidOperationException("v2 sessions use gate channel keys");

    public byte[] DataFrame(ReadOnlySpan<byte> plaintext)
    {
        if (Gate is { } gate) return gate.EncodeTcp(GateMessageType.Data, plaintext);
        var encrypted = Aes.Encrypt(plaintext);
        return encrypted.ToFrame(_seq.Allocate()).Encode();
    }

    public byte[] HeartbeatFrame()
    {
        if (Gate is { } gate) return gate.EncodeTcp(GateMessageType.Heartbeat, GateHeartbeat());
        var unixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var uptimeMicros = Stopwatch.GetTimestamp() - _startedAtTimestamp;
        var payload = HeartbeatMessage.Now(unixMs, uptimeMicros);
        return Frame.Create(FrameType.Heartbeat, payload, _seq.Allocate()).Encode();
    }

    public static byte[] GateHeartbeat()
    {
        var body = new byte[GateHeartbeatLength];
        BinaryPrimitives.WriteInt64BigEndian(body, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return body;
    }
}
