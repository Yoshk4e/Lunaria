using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

[GameTable("P_ItemTable.json", Root = "P_ItemTable")]
public record PItemTable : TableRow
{
    public uint Id { get; init; }
    public int ShowType { get; init; }
    public int UseType { get; init; }
    public List<uint> Param { get; init; } = [];
    public bool AutoUse { get; init; }
    public int RedPointType { get; init; }
    public int Rare { get; init; }
    public uint HoldLimit { get; init; }
    public uint UseLimit { get; init; }
    public ItemLimitOverflow LimitDiscard { get; init; }
    public ItemTimeLimitType TimeLimitType { get; init; }
    public List<uint> ExchangeItem { get; init; } = [];
    public string AbsoluteExpireTime { get; init; } = "";
    public bool ExpireTimeType { get; init; }
    public uint ExpireCDSecond { get; init; }
    public ItemRefreshType ClearCycle { get; init; }

    [JsonIgnore]
    public uint? CharacterId =>
        (ItemUseType)UseType == ItemUseType.AddCharacter && Param.Count > 0 ? Param[0] : null;

    [JsonIgnore]
    public uint? EquipmentId =>
        (ItemUseType)UseType == ItemUseType.AddEquipment && Param.Count > 0 ? Param[0] : null;

    [JsonIgnore]
    public uint? MotiveId =>
        (ItemUseType)UseType == ItemUseType.AddMotive && Param.Count > 0 ? Param[0] : null;

    [JsonIgnore]
    public SelectAwardParameters? SelectAward =>
        (ItemUseType)UseType == ItemUseType.SelectAward ? SelectAwardParameters.Decode(Param) : null;
}

public sealed record SelectAwardParameters(uint SelectionCount, IReadOnlyList<ItemGrant> Options)
{
    internal static SelectAwardParameters? Decode(IReadOnlyList<uint> parameters)
    {
        // The native layout is [selection count, reward item ID, quantity, ...].
        if (parameters is not [var selectionCount, _, _, ..] || parameters.Count % 2 == 0)
            return null;

        var options = new ItemGrant[(parameters.Count - 1) / 2];
        if (selectionCount == 0 || selectionCount > options.Length) return null;

        for (var index = 0; index < options.Length; index++)
        {
            var itemIndex = 1 + index * 2;
            options[index] = new ItemGrant(parameters[itemIndex], parameters[itemIndex + 1]);
        }

        return new SelectAwardParameters(selectionCount, options);
    }
}
