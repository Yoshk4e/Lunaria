using System.Buffers.Binary;
using Lunaria.Silver;
using Xunit;

namespace Lunaria.Tests;

public sealed class GateHeartbeatTests
{
    // SilverConnection::GetHeartbeatOptions and its ping/pong callbacks use UDP types 2/3 and two BE uint64s.
    [Fact]
    public void UdpPongPreservesClientTimestamp()
    {
        var ping = GateUdpHeartbeat.Decode(Convert.FromHexString("01020304050607080000000000000000"));
        var pong = ping with { ServerTimestampMs = 0x1112131415161718 };

        Assert.Equal(Convert.FromHexString("01020304050607081112131415161718"), pong.Encode());
        Assert.Equal(2, (byte)GateUdpType.Ping);
        Assert.Equal(3, (byte)GateUdpType.Pong);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(15)]
    [InlineData(17)]
    public void UdpRejectsWrongHeartbeatLength(int length)
    {
        Assert.Throws<ArgumentException>(() => GateUdpHeartbeat.Decode(new byte[length]));
    }

    [Fact]
    public void TcpAckUsesBigEndianTimestamp()
    {
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var body = SessionCodec.GateHeartbeat();
        var after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        Assert.Equal(12, body.Length);
        Assert.InRange(BinaryPrimitives.ReadInt64BigEndian(body), before, after);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(sizeof(long))));
    }
}
