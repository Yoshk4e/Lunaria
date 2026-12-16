using System.Security.Cryptography;
using System.Text;

namespace Lunaria.SdkServer.Services;

public sealed class SdkServerIdentity : IDisposable
{
    public const string PublicKeyFileName = "seele_sdk_public_key.txt";
    private const string P256Oid = "1.2.840.10045.3.1.7";
    private readonly ECDiffieHellman _key;
    private readonly object _keyLock = new();

    public SdkServerIdentity(string privateKeyPath)
    {
        PrivateKeyPath = Path.GetFullPath(privateKeyPath);
        var directory = Path.GetDirectoryName(PrivateKeyPath)!;
        Directory.CreateDirectory(directory);
        _key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        if (!File.Exists(PrivateKeyPath))
        {
            using var file = new FileStream(PrivateKeyPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(file, new UTF8Encoding(false));
            writer.Write(_key.ExportPkcs8PrivateKeyPem());
        }
        _key.ImportFromPem(File.ReadAllText(PrivateKeyPath));
        ValidateCurve(_key);
        PublicKey = Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo());
        PublicKeyPath = Path.Combine(directory, PublicKeyFileName);
        File.WriteAllText(PublicKeyPath, PublicKey, new UTF8Encoding(false));
    }

    public string PrivateKeyPath { get; }
    public string PublicKeyPath { get; }
    public string PublicKey { get; }

    public SdkV3Session CreateSession(string clientPublicKey)
    {
        var encoded = Convert.FromBase64String(clientPublicKey);
        using var client = ECDiffieHellman.Create();
        client.ImportSubjectPublicKeyInfo(encoded, out var consumed);
        if (consumed != encoded.Length) throw new CryptographicException("trailing SDK public key data");
        ValidateCurve(client);
        byte[] key;
        lock (_keyLock)
            key = _key.DeriveKeyFromHash(client.PublicKey, HashAlgorithmName.SHA256);
        try
        {
            return new SdkV3Session(key);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static void ValidateCurve(ECDiffieHellman key)
    {
        if (key.ExportParameters(false).Curve.Oid.Value != P256Oid)
            throw new CryptographicException("SDK key must use P-256");
    }

    public void Dispose() => _key.Dispose();
}
