using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Net;
using Lunaria.GameServer.Net;
using Lunaria.Silver;
using Xunit;

namespace Lunaria.Tests;

public sealed class GateCryptoTests
{
    private const ulong ConnectionId = 0x0102030405060708;
    private const string ServerPrivateKey = "5dab087e624a8a4b79e17f8b83800ee66f3bb1292618b6fd1c2f8b27ff88e0eb";
    private const string ClientHello = "00018520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a";
    private const string ServerHello = "00010000000001020304050607081e61de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f";

    [Fact]
    public void DerivationMatchesPythonBlake2bVector()
    {
        var keys = FixedKeys();
        Assert.Equal("E4D6D61BBE381B4CA6D83315A5E25BC211F8BD1950DD1254B6338CE1F021C10F", Convert.ToHexString(keys.TcpReceive));
        Assert.Equal("A1A4637829977C85983F259D2991B62161C5A0EB38AB6B76A527665AB252C916", Convert.ToHexString(keys.TcpSend));
        Assert.Equal("BC8730A2D33591B7F5BF285BD46772660C7746678EEF934272D22A54301F12A3", Convert.ToHexString(keys.UdpReceive));
        Assert.Equal("5BB576E8F5552A1BE9762DDB75C90712A8BDEAF2D8710BC84827894FCBB26566", Convert.ToHexString(keys.UdpSend));
        Assert.Equal(Convert.FromHexString(ServerHello)[16..], GateKeys.PublicKey(Convert.FromHexString(ServerPrivateKey)));
    }

    [Fact]
    public void RejectsLowOrderClientKey()
    {
        var hello = new byte[GateHandshake.ClientHelloLength];
        BinaryPrimitives.WriteUInt16BigEndian(hello, GateHandshake.Version);
        Assert.Throws<CryptographicException>(() =>
            GateKeys.DeriveServer(Convert.FromHexString(ServerPrivateKey), hello, Convert.FromHexString(ServerHello)));
    }

    [Fact]
    public void CipherMatchesAes256GcmEmptyVector()
    {
        using var cipher = new GateCipher(new byte[GateKeys.KeyLength]);
        var encrypted = cipher.Encrypt(0, [], []);
        Assert.Equal(new byte[GatePacket.NonceLength], encrypted[..GatePacket.NonceLength]);
        Assert.Equal("530F8AFBC74536B9A963B4F1C4CB738B", Convert.ToHexString(encrypted[GatePacket.NonceLength..]));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public void CipherRejectsShorterAesKeys(int length)
    {
        Assert.Throws<ArgumentException>(() => new GateCipher(new byte[length]));
    }

    [Fact]
    public void TcpAuthenticatesHeader()
    {
        using var sender = ClientSession();
        using var receiver = new GateSession(FixedKeys(), ConnectionId);
        var wire = sender.EncodeTcp(GateMessageType.Data, [1, 2, 3]);
        var altered = AsFrame(wire, GateMessageType.Heartbeat);
        Assert.Throws<AuthenticationTagMismatchException>(() => receiver.DecodeTcp(altered));
        Assert.Equal([1, 2, 3], receiver.DecodeTcp(AsFrame(wire)));
    }

    [Fact]
    public void TcpRequiresConsecutiveCounters()
    {
        using var sender = ClientSession();
        using var receiver = new GateSession(FixedKeys(), ConnectionId);
        var first = sender.EncodeTcp(GateMessageType.Data, [1]);
        var second = sender.EncodeTcp(GateMessageType.Data, [2]);
        Assert.Throws<CryptographicException>(() => receiver.DecodeTcp(AsFrame(second)));
        Assert.Equal([1], receiver.DecodeTcp(AsFrame(first)));
        Assert.Throws<CryptographicException>(() => receiver.DecodeTcp(AsFrame(first)));
        Assert.Equal([2], receiver.DecodeTcp(AsFrame(second)));
    }

    [Fact]
    public void UdpAllowsReorderingButRejectsReplay()
    {
        using var sender = ClientSession();
        using var receiver = new GateSession(FixedKeys(), ConnectionId);
        var first = sender.EncodeUdp(GateMessageType.Data, [1]);
        var second = sender.EncodeUdp(GateMessageType.Data, [2]);
        Assert.Equal(new byte[] { (byte)GateMessageType.Data, 2 }, receiver.DecodeUdp(second));
        Assert.Equal(new byte[] { (byte)GateMessageType.Data, 1 }, receiver.DecodeUdp(first));
        Assert.Throws<CryptographicException>(() => receiver.DecodeUdp(first));
    }

    [Fact]
    public void UdpRejectsPacketsOutsideReplayWindow()
    {
        using var sender = ClientSession();
        using var receiver = new GateSession(FixedKeys(), ConnectionId);
        var first = sender.EncodeUdp(GateMessageType.Data, [1]);
        byte[] newest = [];
        for (var counter = 1; counter <= 64; counter++) newest = sender.EncodeUdp(GateMessageType.Data, [2]);
        receiver.DecodeUdp(newest);
        Assert.Throws<CryptographicException>(() => receiver.DecodeUdp(first));
    }

    [Fact]
    public void ForgedUdpDoesNotAdvanceReplayWindow()
    {
        using var sender = ClientSession();
        using var receiver = new GateSession(FixedKeys(), ConnectionId);
        var original = sender.EncodeUdp(GateMessageType.Data, [1]);
        var forged = (byte[])original.Clone();
        BinaryPrimitives.WriteUInt64LittleEndian(forged.AsSpan(sizeof(ulong)), 1000);
        Assert.Throws<AuthenticationTagMismatchException>(() => receiver.DecodeUdp(forged));
        Assert.Equal(new byte[] { (byte)GateMessageType.Data, 1 }, receiver.DecodeUdp(original));
    }

    [Fact]
    public void UdpAuthenticatesConnectionId()
    {
        using var sender = ClientSession();
        using var receiver = new GateSession(FixedKeys(), ConnectionId + 1);
        var forged = sender.EncodeUdp(GateMessageType.Data, [1]);
        BinaryPrimitives.WriteUInt64BigEndian(forged, ConnectionId + 1);
        Assert.Throws<AuthenticationTagMismatchException>(() => receiver.DecodeUdp(forged));
    }

    [Fact]
    public void RejectsNonzeroNonceSuffix()
    {
        using var cipher = new GateCipher(new byte[GateKeys.KeyLength]);
        var forged = cipher.Encrypt(0, [1], []);
        forged[8] = 1;
        Assert.Throws<CryptographicException>(() => cipher.Decrypt(forged, []));
    }

    [Fact]
    public async Task ReaderHandlesCoalescedGatePackets()
    {
        var first = GatePacket.Plaintext(GateMessageType.ClientHello, Convert.FromHexString(ClientHello));
        var second = GatePacket.Plaintext(GateMessageType.ServerHello, Convert.FromHexString(ServerHello));
        using var reader = new FrameReader(new MemoryStream([.. first, .. second]), gateV2: true);
        Assert.Equal(Convert.FromHexString(ClientHello), (await reader.NextFrameAsync())!.Payload);
        Assert.Equal(Convert.FromHexString(ServerHello), (await reader.NextFrameAsync())!.Payload);
        Assert.Null(await reader.NextFrameAsync());
    }

    [Fact]
    public async Task ReaderRejectsTruncatedGatePacket()
    {
        using var reader = new FrameReader(new MemoryStream([1, 0, 0, 0, 10, 1]), gateV2: true);
        await Assert.ThrowsAsync<IOException>(() => reader.NextFrameAsync());
    }

    [Fact]
    public void LegacyUdpCannotRouteIntoGateSession()
    {
        var registry = new UdpSessionRegistry();
        using var gate = new GateSession(FixedKeys(), ConnectionId);
        var channel = registry.Bind(ConnectionId, ConnectionId, 7777, gate);
        Assert.False(registry.TryRoute(ConnectionId, [1, 2, 3], 3, new IPEndPoint(IPAddress.Loopback, 12345)));
        Assert.False(channel.Inbound.TryRead(out _));
    }

    private static GateKeys FixedKeys() => GateKeys.DeriveServer(
        Convert.FromHexString(ServerPrivateKey), Convert.FromHexString(ClientHello), Convert.FromHexString(ServerHello));

    private static GateSession ClientSession()
    {
        var server = FixedKeys();
        return new GateSession(new GateKeys(server.TcpSend, server.TcpReceive, server.UdpSend, server.UdpReceive), ConnectionId);
    }

    private static Frame AsFrame(byte[] wire, GateMessageType? type = null) =>
        Frame.CreateRaw((byte)(type ?? (GateMessageType)wire[0]), 0, 0, 0, wire[GatePacket.HeaderLength..]);
}
