using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Security.Cryptography;
using Lunaria.Silver;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Math.EC.Rfc7748;
using Xunit;

namespace Lunaria.Tests;

public sealed class GateHandshakeTests
{
    [Fact]
    public async Task FreshHandshakePreservesApplicationCounters()
    {
        var clientToServer = new Pipe();
        var serverToClient = new Pipe();
        using var serverInput = new FrameReader(clientToServer.Reader.AsStream(), gateV2: true);
        using var clientInput = new FrameReader(serverToClient.Reader.AsStream(), gateV2: true);
        using var serverOutput = serverToClient.Writer.AsStream();
        using var clientOutput = clientToServer.Writer.AsStream();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var serverTask = GateHandshake.EstablishAsync(serverInput, serverOutput, 7777, timeout.Token);
        var privateKey = Convert.FromHexString("77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a");
        var publicKey = new byte[GateKeys.KeyLength];
        X25519.ScalarMultBase(privateKey, 0, publicKey, 0);
        byte[] hello = [0, 1, .. publicKey];
        await clientOutput.WriteAsync(GatePacket.Plaintext(GateMessageType.ClientHello, hello), timeout.Token);
        var serverHello = (await clientInput.NextFrameAsync(timeout.Token))!;
        Assert.Equal((byte)GateMessageType.ServerHello, serverHello.Type);
        Assert.Equal(48, serverHello.Payload.Length);
        Assert.Equal(7777, BinaryPrimitives.ReadUInt16BigEndian(serverHello.Payload.AsSpan(14)));
        var connectionId = BinaryPrimitives.ReadUInt64BigEndian(serverHello.Payload.AsSpan(6));
        using var client = DeriveClient(privateKey, hello, serverHello.Payload, connectionId);
        var finished = new byte[GateHandshake.ClientFinishedLength];
        finished[0] = 1;
        await clientOutput.WriteAsync(client.EncodeTcp(GateMessageType.ClientFinished, finished), timeout.Token);
        var serverFinished = (await clientInput.NextFrameAsync(timeout.Token))!;
        Assert.Equal((byte)GateMessageType.ServerFinished, serverFinished.Type);
        var result = client.DecodeTcp(serverFinished);
        Assert.Equal(GateHandshake.ServerFinishedLength, result.Length);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32BigEndian(result));
        var established = await serverTask;
        using var server = established.Gate!;
        Assert.Equal(connectionId, established.NotifySessionId);
        var codec = new SessionCodec(established);
        await serverOutput.WriteAsync(codec.DataFrame([10, 20, 30]), timeout.Token);
        Assert.Equal([10, 20, 30], client.DecodeTcp((await clientInput.NextFrameAsync(timeout.Token))!));
        await clientOutput.WriteAsync(client.EncodeTcp(GateMessageType.Data, [40, 50]), timeout.Token);
        Assert.Equal([40, 50], server.DecodeTcp((await serverInput.NextFrameAsync(timeout.Token))!));
        Assert.Equal(new byte[] { (byte)GateMessageType.Data, 60 },
            server.DecodeUdp(client.EncodeUdp(GateMessageType.Data, [60])));
    }

    private static GateSession DeriveClient(byte[] privateKey, byte[] hello, byte[] serverHello, ulong connectionId)
    {
        var shared = new byte[GateKeys.KeyLength];
        Assert.True(X25519.CalculateAgreement(privateKey, 0, serverHello, 16, shared, 0));
        var material = Hash([.. shared, .. hello.AsSpan(2), .. serverHello.AsSpan(16)], 64);
        var transcript = Hash([.. hello, .. serverHello], GateKeys.KeyLength);
        var receive = material[..GateKeys.KeyLength];
        var send = material[GateKeys.KeyLength..];
        using var keys = new GateKeys(
            Hash([.. "silver-gate-v1/tcp"u8, .. transcript], GateKeys.KeyLength, receive),
            Hash([.. "silver-gate-v1/tcp"u8, .. transcript], GateKeys.KeyLength, send),
            Hash([.. "silver-gate-v1/udp"u8, .. transcript], GateKeys.KeyLength, receive),
            Hash([.. "silver-gate-v1/udp"u8, .. transcript], GateKeys.KeyLength, send));
        return new GateSession(keys, connectionId);
    }

    private static byte[] Hash(byte[] input, int length, byte[]? key = null)
    {
        var hash = key is null ? new Blake2bDigest(length * 8) : new Blake2bDigest(key, length, null, null);
        hash.BlockUpdate(input, 0, input.Length);
        var output = new byte[length];
        hash.DoFinal(output, 0);
        return output;
    }
}
