using System.Security.Cryptography;
using System.Text;

namespace Lunaria.SdkServer.Services;

public sealed class SdkV3Session : IDisposable
{
    public const int NonceLength = 12;
    public const int TagLength = 16;
    public const int KeyLength = 32;
    private readonly AesGcm _aes;

    public SdkV3Session(byte[] key)
    {
        if (key.Length != KeyLength) throw new ArgumentException("SDK v3 AES key must be 32 bytes");
        _aes = new AesGcm(key, TagLength);
    }

    public string Decrypt(string ciphertext) => Encoding.UTF8.GetString(Decrypt(Convert.FromBase64String(ciphertext)));

    public byte[] Decrypt(ReadOnlySpan<byte> blob)
    {
        if (blob.Length < NonceLength + TagLength)
            throw new CryptographicException("SDK encrypted body is too short");
        var plaintext = new byte[blob.Length - NonceLength - TagLength];
        _aes.Decrypt(blob[..NonceLength], blob.Slice(NonceLength, plaintext.Length), blob[^TagLength..], plaintext);
        return plaintext;
    }

    public string Encrypt(string plaintext)
    {
        var bytes = Encoding.UTF8.GetBytes(plaintext);
        var blob = new byte[NonceLength + bytes.Length + TagLength];
        RandomNumberGenerator.Fill(blob.AsSpan(0, NonceLength));
        _aes.Encrypt(blob.AsSpan(0, NonceLength), bytes,
            blob.AsSpan(NonceLength, bytes.Length), blob.AsSpan(blob.Length - TagLength));
        return Convert.ToBase64String(blob);
    }

    public void Dispose() => _aes.Dispose();
}
