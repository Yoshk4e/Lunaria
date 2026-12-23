namespace Lunaria.Game.Resources.Tables;

// DataEnumTypeConfig.lua: ESettingType, ESettingSaveLevel and ESubSystemType.
public enum SettingValueType
{
    Discrete = 1,
    Float = 2,
    InputKey = 3
}

public enum SettingSaveLevel
{
    Local = 1,
    Server = 2
}

public enum SettingModule : uint
{
    Graphics = 1,
    Input,
    Audio,
    Camera,
    MultiLanguage,
    Minimap,
    Explore,
    Battle
}

public enum CustomSettingId : uint
{
    NavSave = 1000001,
    CameraDistance = 1000100,
    ResetPoint = 1000200,
    CharacterTrainingBriefDesc = 1000301,
    GuideNpc = 1000401,
    BattleSuggestDifficultyDowngrade = 1000501,
    BattleNum = 1000502,
    AssistNum = 1000503,
    WindowNum = 1000504,
    AvgReactTime = 1000505,
    ClueBoardNewFirstOpen = 1000801,
    ClueBoardNewPerformRead = 1000802,
    BigMonthCardPeriodStart = 1000901,
    GoTrackTypeData = 1001001,
    BalatroFlowAnimScale = 1001101,
    TaskNavCommonTask = 2000001,
    TaskPopupCommonTask = 2000101
}

[GameTable("C_SettingConfig.json", Root = "C_SettingConfig")]
public record CSettingConfig : TableRow
{
    public uint Id { get; init; }
    public SettingValueType Type { get; init; }
    public SettingSaveLevel SaveLevel { get; init; }
    public SettingModule SubType { get; init; }
    public string Default { get; init; } = "";
    public List<uint> OptionId { get; init; } = [];
    public List<float> FloatRange { get; init; } = [];
    public uint BEnable { get; init; }
    public uint BValid { get; init; }
    public List<uint> BReadOnly { get; init; } = [];
}

[GameTable("C_SettingTypeDiscreteDisplay.json", Root = "C_SettingTypeDiscreteDisplay")]
public record CSettingTypeDiscreteDisplay : TableRow
{
    public uint Id { get; init; }
    public List<uint> OptionDisplay { get; init; } = [];
}

[GameTable("C_SettingTypeInputKeyDisplay.json", Root = "C_SettingTypeInputKeyDisplay")]
public record CSettingTypeInputKeyDisplay : TableRow
{
    public uint Id { get; init; }
    public List<string> KeyList { get; init; } = [];
}
