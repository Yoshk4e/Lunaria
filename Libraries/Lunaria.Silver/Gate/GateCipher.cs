using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Lunaria.Silver;

public sealed class GateCipher : IDisposable
{
    private readonly AesGcm _aes;

    public GateCipher(byte[] key)
    {
        if (key.Length != GateKeys.KeyLength) throw new ArgumentException("gate AES key must be 32 bytes");
        _aes = new AesGcm(key, GatePacket.TagLength);
    }

    public byte[] Encrypt(ulong counter, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
    {
        var body = new byte[GatePacket.CipherOverhead + plaintext.Length];
        BinaryPrimitives.WriteUInt64LittleEndian(body, counter);
        _aes.Encrypt(body.AsSpan(0, GatePacket.NonceLength), plaintext,
            body.AsSpan(GatePacket.NonceLength, plaintext.Length),
            body.AsSpan(body.Length - GatePacket.TagLength), associatedData);
        return body;
    }

    public byte[] Decrypt(ReadOnlySpan<byte> body, ReadOnlySpan<byte> associatedData)
    {
        if (body.Length < GatePacket.CipherOverhead ||
            BinaryPrimitives.ReadUInt32LittleEndian(body[8..]) != 0)
            throw new CryptographicException("invalid gate nonce or encrypted body length");
        var plaintext = new byte[body.Length - GatePacket.CipherOverhead];
        _aes.Decrypt(body[..GatePacket.NonceLength],
            body.Slice(GatePacket.NonceLength, plaintext.Length), body[^GatePacket.TagLength..],
            plaintext, associatedData);
        return plaintext;
    }

    public void Dispose() => _aes.Dispose();
}
