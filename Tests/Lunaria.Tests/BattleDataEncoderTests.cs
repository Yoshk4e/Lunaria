using System.Buffers.Binary;
using System.Security.Cryptography;
using Lunaria.Game.Battle;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;
using Xunit;

namespace Lunaria.Tests;

public sealed class BattleDataEncoderTests
{
    // Fixed KDF outputs calculated separately from the encoder using the document's unsigned arithmetic.
    public static TheoryData<ulong, uint, ulong, int, string> DerivationCases => new() {
        { 1, 1, 1, 2, "26FEC064DB68EE2B66FA4974AB843ACE" },
        { 1, 1, 2, 1, "E230AA045A96BE5C44EB9D94EBB61C1F" },
        { 1, 1, 4, 0, "8C350CE98277F085DE0607DFA2FCF960" },
        { ulong.MaxValue, uint.MaxValue, ulong.MaxValue, 0, "EAECCF2DF74F2D622D21FF31C84F6F4E" }
    };

    [Theory]
    [MemberData(nameof(DerivationCases))]
    public void RoundTripUsesDocumentKey(ulong roleId, uint worldId, ulong attributeId, int type, string keyHex)
    {
        foreach (var length in new[] { 1, 4, 11, 12, 13, 27, 28, 29, 61, 64, 257 })
        {
            var payload = Enumerable.Range(0, length).Select(index => (byte)index).ToArray();
            var wire = BattleDataEncoder.Encode(payload, roleId, worldId, attributeId);
            var plaintext = Decrypt(wire, type, Convert.FromHexString(keyHex));
            Assert.Equal((uint)payload.Length, BinaryPrimitives.ReadUInt32LittleEndian(plaintext));
            Assert.Equal(payload, plaintext.AsSpan(sizeof(uint), payload.Length).ToArray());
            Assert.All(plaintext.Skip(sizeof(uint) + payload.Length), value => Assert.Equal((byte)0, value));
            var alignment = type switch { 0 => 16, 1 => 4, _ => 1 };
            Assert.Equal((sizeof(uint) + length + alignment - 1) / alignment * alignment, wire.Length);
        }
    }

    [Theory]
    [InlineData(61, "3D000000")]
    [InlineData(64, "40000000")]
    public void LengthHeaderMatchesClient(int length, string expectedHeader)
    {
        const ulong AesAttributeId = 4;
        const int AesTransform = 0;
        var key = Convert.FromHexString("8C350CE98277F085DE0607DFA2FCF960");
        var wire = BattleDataEncoder.Encode(new byte[length], 1, 1, AesAttributeId);
        var plaintext = Decrypt(wire, AesTransform, key);

        Assert.Equal(Convert.FromHexString(expectedHeader), plaintext.AsSpan(0, sizeof(uint)).ToArray());
    }

    [Theory]
    [InlineData(1ul, 2, "26FEC064DB68EE2B66FA4974AB843ACE")]
    [InlineData(4ul, 0, "8C350CE98277F085DE0607DFA2FCF960")]
    public void EmptyPayloadHasLengthHeader(ulong attributeId, int type, string keyHex)
    {
        var plaintext = Decrypt(BattleDataEncoder.Encode([], 1, 1, attributeId), type, Convert.FromHexString(keyHex));
        Assert.All(plaintext, value => Assert.Equal((byte)0, value));
    }

    [Fact]
    public void XxteaRejectsEmptyPayload()
    {
        Assert.Throws<ArgumentException>(() => BattleDataEncoder.Encode([], 1, 1, 2));
    }

    private static byte[] Decrypt(byte[] wire, int type, byte[] key)
    {
        if (type == 0)
        {
            using var aes = Aes.Create();
            aes.Key = key;
            return aes.DecryptEcb(wire, PaddingMode.None);
        }
        if (type == 1) return DecryptXxtea(wire, key);

        var rc4 = new RC4Engine();
        rc4.Init(false, new KeyParameter(key));
        var plaintext = new byte[wire.Length];
        rc4.ProcessBytes(wire, 0, wire.Length, plaintext, 0);
        return plaintext;
    }

    private static byte[] DecryptXxtea(byte[] wire, byte[] key)
    {
        const uint Delta = 0x9E3779B9;
        var words = Enumerable.Range(0, wire.Length / sizeof(uint))
            .Select(index => BinaryPrimitives.ReadUInt32LittleEndian(wire.AsSpan(index * sizeof(uint)))).ToArray();
        var keyWords = Enumerable.Range(0, 4)
            .Select(index => BinaryPrimitives.ReadUInt32LittleEndian(key.AsSpan(index * sizeof(uint)))).ToArray();
        unchecked
        {
            var sum = (uint)(6 + 52 / words.Length) * Delta;
            var next = words[0];
            while (sum != 0)
            {
                var selector = (int)(sum >> 2) & 3;
                for (var position = words.Length - 1; position >= 0; position--)
                {
                    var previous = words[(position + words.Length - 1) % words.Length];
                    var mix = ((previous >> 5 ^ next << 2) + (next >> 3 ^ previous << 4))
                              ^ ((sum ^ next) + (keyWords[(position & 3) ^ selector] ^ previous));
                    next = words[position] -= mix;
                }
                sum -= Delta;
            }
        }
        var plaintext = new byte[wire.Length];
        for (var index = 0; index < words.Length; index++)
            BinaryPrimitives.WriteUInt32LittleEndian(plaintext.AsSpan(index * sizeof(uint)), words[index]);
        return plaintext;
    }
}
