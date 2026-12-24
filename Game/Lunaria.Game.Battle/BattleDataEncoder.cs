using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Lunaria.Game.Battle;

public static class BattleDataEncoder
{
    private const int HeaderSize = sizeof(uint);
    private const int AesBlockSize = 16;
    private const int WordSize = sizeof(uint);
    private const uint TeaDelta = 0x9E3779B9;
    private const ulong MixMultiplier1 = 0xFF51AFD7ED558CCD;
    private const ulong MixMultiplier2 = 0xC4CEB9FE1A85EC53;
    private const ulong RoleSalt = 0x9E3779B97F4A7C15;
    private const ulong WorldSalt = 0xBF58476D1CE4E5B9;
    private const ulong AttributeSalt = 0x94D049BB133111EB;
    private const ulong TransformSalt = 0x3C79AC492BA7B653;
    private const ulong KeyLowSalt = 0xA24BAED4963EE407;
    private const ulong KeyHighSalt = 0x9FB21C651E98DF25;

    public static byte[] Encode(ReadOnlySpan<byte> payload, ulong roleId, uint worldId, ulong attributeId)
    {
        var parameters = Derive(roleId, worldId, attributeId);
        if (parameters.Type == TransformType.Xxtea && payload.IsEmpty)
            throw new ArgumentException("XXTEA battle rows require a nonempty protobuf payload.", nameof(payload));

        var alignment = parameters.Type switch {
            TransformType.Aes => AesBlockSize,
            TransformType.Xxtea => WordSize,
            _ => 1
        };
        var length = checked(HeaderSize + payload.Length);
        var framed = new byte[checked((length + alignment - 1) / alignment * alignment)];
        BinaryPrimitives.WriteUInt32LittleEndian(framed, checked((uint)payload.Length));
        payload.CopyTo(framed.AsSpan(HeaderSize));

        switch (parameters.Type)
        {
            case TransformType.Aes:
                using (var aes = Aes.Create())
                {
                    aes.Key = parameters.Key;
                    return aes.EncryptEcb(framed, PaddingMode.None);
                }
            case TransformType.Xxtea:
                EncryptXxtea(framed, parameters.Key);
                break;
            case TransformType.Rc4:
                ApplyRc4(framed, parameters.Key);
                break;
        }
        return framed;
    }

    private static Parameters Derive(ulong roleId, uint worldId, ulong attributeId)
    {
        unchecked
        {
            var mixed = Mix(RoleSalt + roleId);
            mixed = Mix(((ulong)worldId + WorldSalt) ^ mixed);
            mixed = Mix((attributeId + AttributeSalt) ^ mixed);
            var key = new byte[AesBlockSize];
            BinaryPrimitives.WriteUInt64LittleEndian(key, Mix(mixed ^ KeyLowSalt));
            BinaryPrimitives.WriteUInt64LittleEndian(key.AsSpan(sizeof(ulong)), Mix(mixed ^ KeyHighSalt));
            return new((TransformType)(Mix(mixed ^ TransformSalt) % 3), key);
        }
    }

    private static ulong Mix(ulong value)
    {
        unchecked
        {
            value = (value ^ (value >> 33)) * MixMultiplier1;
            value = (value ^ (value >> 33)) * MixMultiplier2;
            return value ^ (value >> 33);
        }
    }

    private static void EncryptXxtea(Span<byte> buffer, ReadOnlySpan<byte> key)
    {
        var words = new uint[buffer.Length / WordSize];
        Span<uint> keyWords = stackalloc uint[4];
        for (var index = 0; index < words.Length; index++)
            words[index] = BinaryPrimitives.ReadUInt32LittleEndian(buffer[(index * WordSize)..]);
        for (var index = 0; index < keyWords.Length; index++)
            keyWords[index] = BinaryPrimitives.ReadUInt32LittleEndian(key[(index * WordSize)..]);

        unchecked
        {
            uint sum = 0;
            var previous = words[^1];
            var rounds = 6 + 52 / words.Length;
            for (var round = 0; round < rounds; round++)
            {
                sum += TeaDelta;
                var selector = (int)(sum >> 2) & 3;
                for (var position = 0; position < words.Length; position++)
                {
                    var next = words[(position + 1) % words.Length];
                    var mix = ((previous >> 5 ^ next << 2) + (next >> 3 ^ previous << 4))
                              ^ ((sum ^ next) + (keyWords[(position & 3) ^ selector] ^ previous));
                    previous = words[position] += mix;
                }
            }
        }

        for (var index = 0; index < words.Length; index++)
            BinaryPrimitives.WriteUInt32LittleEndian(buffer[(index * WordSize)..], words[index]);
    }

    private static void ApplyRc4(Span<byte> buffer, ReadOnlySpan<byte> key)
    {
        const int StateSize = 256;
        const int StateMask = StateSize - 1;
        Span<byte> state = stackalloc byte[StateSize];
        for (var index = 0; index < state.Length; index++)
            state[index] = (byte)index;

        var swapIndex = 0;
        for (var index = 0; index < state.Length; index++)
        {
            swapIndex = (swapIndex + state[index] + key[index % key.Length]) & StateMask;
            (state[index], state[swapIndex]) = (state[swapIndex], state[index]);
        }

        var streamIndex = 0;
        swapIndex = 0;
        for (var offset = 0; offset < buffer.Length; offset++)
        {
            streamIndex = (streamIndex + 1) & StateMask;
            swapIndex = (swapIndex + state[streamIndex]) & StateMask;
            (state[streamIndex], state[swapIndex]) = (state[swapIndex], state[streamIndex]);
            buffer[offset] ^= state[(state[streamIndex] + state[swapIndex]) & StateMask];
        }
    }

    private enum TransformType { Aes, Xxtea, Rc4 }
    private sealed record Parameters(TransformType Type, byte[] Key);
}
