using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Protobuf;

namespace Lunaria.Game.Resources;

// Native row parser 0x146114570; names from SPMonsterFightAttributeRow reflection.
internal enum BattleAttribute
{
    AttributeGrowthId = 3,
    MaxHp = 4,
    Attack = 5,
    Defense = 6,
    ElementDamageResistance = 7,
    Tenacity = 8,
    MaxStun = 9,
    SlashSpecialization = 10,
    StrikeSpecialization = 11,
    PierceSpecialization = 12,
    FireSpecialization = 13,
    IceSpecialization = 14,
    ThunderSpecialization = 15,
    GravitySpecialization = 16,
    RadiationSpecialization = 17,
    BurstSpecialization = 18,
    SilverResistance = 20,
    BlackIronResistance = 21,
    FireResistance = 22,
    IceResistance = 23,
    ThunderResistance = 24,
    GravityResistance = 25,
    RadiationResistance = 26,
    StaggerMax = 27,
    StaggerRecoveryDelay = 28,
    StaggerRecoveryRate = 29,
    StaggerProtectionTime = 30,
    CounterattackMax = 31,
    CounterattackRecoveryDelay = 32,
    CounterattackRecoveryRate = 33,
    CounterattackProtectionTime = 34,
    CounterattackMultiplier = 35,
    AbnormalElementThreshold = 36,
    PursuitDamageScale = 37,
    PursuitDamageScaleReduction = 38,
    PursuitDamage = 39,
    PursuitDamageReduction = 40,
    StaggerTriggerCount = 41
}

internal sealed class BattleAttributeProfile(Dictionary<BattleAttribute, int> attributes)
{
    private const int RowIdField = 1;
    private const int AttributeIdField = 2;
    private const ulong RowIdScale = 1000;
    private const ulong RowIdOffset = 1;
    private static readonly JsonSerializerOptions Options = new() {
        Converters = { new JsonStringEnumConverter<BattleAttribute>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static BattleAttributeProfile Load(string path)
    {
        var attributes = Read<Dictionary<BattleAttribute, int>>(path);
        return Create(attributes, path);
    }

    public static Dictionary<uint, BattleAttributeProfile> LoadRows(string path)
    {
        var rows = Read<Dictionary<uint, Dictionary<BattleAttribute, int>>>(path);
        if (rows is null || rows.ContainsKey(0))
            throw new ResourceException(path, "Battle profiles require positive AttributeIDs");

        return rows.ToDictionary(pair => pair.Key, pair => Create(pair.Value, path));
    }

    private static T? Read<T>(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch (JsonException error)
        {
            throw new ResourceException(path, "Invalid battle attribute profile", error);
        }
    }

    private static BattleAttributeProfile Create(Dictionary<BattleAttribute, int>? attributes, string path)
    {
        if (attributes is null || attributes.GetValueOrDefault(BattleAttribute.MaxHp) <= 0
                               || attributes.Any(pair => !Enum.IsDefined(pair.Key)
                                                         || pair.Value < 0 && pair.Key != BattleAttribute.PursuitDamageReduction))
            throw new ResourceException(path, "Battle profile requires positive maxHp and valid attribute values");

        return new(attributes);
    }

    public ByteString Serialize(uint attributeId)
    {
        using var stream = new MemoryStream();
        using var output = new CodedOutputStream(stream, leaveOpen: true);
        output.WriteTag(RowIdField, WireFormat.WireType.Varint);
        output.WriteUInt64((ulong)attributeId * RowIdScale + RowIdOffset);
        output.WriteTag(AttributeIdField, WireFormat.WireType.Varint);
        output.WriteUInt32(attributeId);
        foreach (var (attribute, value) in attributes.OrderBy(pair => pair.Key))
        {
            output.WriteTag((int)attribute, WireFormat.WireType.Varint);
            output.WriteInt32(value);
        }
        output.Flush();
        return ByteString.CopyFrom(stream.GetBuffer(), 0, checked((int)stream.Length));
    }
}
