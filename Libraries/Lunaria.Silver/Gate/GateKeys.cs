using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Math.EC.Rfc7748;

namespace Lunaria.Silver;

public sealed record GateKeys(byte[] TcpReceive, byte[] TcpSend, byte[] UdpReceive, byte[] UdpSend) : IDisposable
{
    public const int KeyLength = 32;

    public static byte[] PublicKey(byte[] privateKey)
    {
        if (privateKey.Length != KeyLength) throw new ArgumentException("X25519 key must be 32 bytes");
        var output = new byte[KeyLength];
        X25519.ScalarMultBase(privateKey, 0, output, 0);
        return output;
    }

    public static GateKeys DeriveServer(byte[] privateKey, byte[] clientHello, byte[] serverHello)
    {
        if (privateKey.Length != KeyLength || clientHello.Length != GateHandshake.ClientHelloLength ||
            serverHello.Length != GateHandshake.ServerHelloLength)
            throw new ArgumentException("invalid gate key exchange input length");
        var shared = new byte[KeyLength];
        if (!X25519.CalculateAgreement(privateKey, 0, clientHello, 2, shared, 0))
            throw new CryptographicException("invalid client X25519 public key");

        var exchange = new Blake2bDigest(512);
        exchange.BlockUpdate(shared, 0, shared.Length);
        exchange.BlockUpdate(clientHello, 2, KeyLength);
        exchange.BlockUpdate(serverHello, 16, KeyLength);
        var directional = new byte[2 * KeyLength];
        exchange.DoFinal(directional, 0);
        CryptographicOperations.ZeroMemory(shared);
        var transcript = Hash([.. clientHello, .. serverHello]);
        try
        {
            var send = directional.AsSpan(0, KeyLength).ToArray();
            var receive = directional.AsSpan(KeyLength).ToArray();
            try
            {
                return new GateKeys(
                    Hash([.. "silver-gate-v1/tcp"u8, .. transcript], receive),
                    Hash([.. "silver-gate-v1/tcp"u8, .. transcript], send),
                    Hash([.. "silver-gate-v1/udp"u8, .. transcript], receive),
                    Hash([.. "silver-gate-v1/udp"u8, .. transcript], send));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(send);
                CryptographicOperations.ZeroMemory(receive);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(directional);
        }
    }

    private static byte[] Hash(byte[] bytes, byte[]? key = null)
    {
        var hash = key is null ? new Blake2bDigest(256) : new Blake2bDigest(key, KeyLength, null, null);
        hash.BlockUpdate(bytes, 0, bytes.Length);
        var output = new byte[KeyLength];
        hash.DoFinal(output, 0);
        return output;
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(TcpReceive);
        CryptographicOperations.ZeroMemory(TcpSend);
        CryptographicOperations.ZeroMemory(UdpReceive);
        CryptographicOperations.ZeroMemory(UdpSend);
    }
}
