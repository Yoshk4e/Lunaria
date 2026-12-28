using System.Text.Json.Serialization;

namespace Lunaria.Game.Resources.Tables;

public enum ProfileCosmetic
{
    HeadIcon,
    HeadFrame,
    Title,
    Decoration
}

[JsonConverter(typeof(JsonStringEnumConverter<ProfileConstant>))]
public enum ProfileConstant
{
    NameLengthLimit,
    NameByteLengthLimit,
    IntroductionLengthLimit,
    IntroductionByteLengthLimit,
    DisplayCharacterCountLimit,
    ChangeNameIntervalSeconds,
    ProfileCacheSeconds,
    PSIntroductionLengthLimit,
    PSIntroductionByteLengthLimit,
    PSIntroductionNumberLengthLimit,
    DefaultHeadIconMale,
    DefaultHeadIconFemale,
    DefaultHeadFrame,
    DefaultTitle,
    DefaultProfileDecoration,
    ChangeFamilyNameIntervalSeconds
}

[GameTable("P_HeadIconTable.json", Root = "P_HeadIconTable")]
public record PHeadIconTable : TableRow
{
    public uint Id { get; init; }
    public bool DefaultUnlock { get; init; }
}

[GameTable("P_HeadFrameTable.json", Root = "P_HeadFrameTable")]
public record PHeadFrameTable : TableRow
{
    public uint Id { get; init; }
    public bool DefaultUnlock { get; init; }
}

[GameTable("P_TitleTable.json", Root = "P_TitleTable")]
public record PTitleTable : TableRow
{
    public uint Id { get; init; }
    public bool DefaultUnlock { get; init; }
}

[GameTable("P_ProfileDecorationTable.json", Root = "P_ProfileDecorationTable")]
public record PProfileDecorationTable : TableRow
{
    public uint Id { get; init; }
    public bool DefaultUnlock { get; init; }
}

[GameTable("P_ProfileConstConfig.json", Root = "P_ProfileConstConfig")]
public record PProfileConstConfig : TableRow
{
    public uint Id { get; init; }
    public ProfileConstant Key { get; init; }
    public string Value { get; init; } = "";
}

[GameTable("P_WhiteSpaceCodePointTable.json", Root = "P_WhiteSpaceCodePointTable")]
public record PWhiteSpaceCodePointTable : TableRow
{
    public uint Id { get; init; }
    public uint CodePointBegin { get; init; }
    public uint CodePointEnd { get; init; }
}

[GameTable("P_DoubleWidthCodePointTable.json", Root = "P_DoubleWidthCodePointTable")]
public record PDoubleWidthCodePointTable : TableRow
{
    public uint Id { get; init; }
    public uint CodePointBegin { get; init; }
    public uint CodePointEnd { get; init; }
}
