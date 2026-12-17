namespace Lunaria.Game.Resources.Tables;

[GameTable("P_GuidePlatformTable.json", Root = "P_GuidePlatformTable")]
public sealed record PGuidePlatformTable : TableRow
{
    public uint Id { get; init; }
    public uint GuideIdPc { get; init; }
    public uint GuideIdMobile { get; init; }
    public uint GuideIdGamepad { get; init; }
    public uint IsSaveLocal { get; init; }
    public GuideLaunchEvent EventType1 { get; init; }
    public string EventArgs1 { get; init; } = "";
    public GuideLaunchEvent EventType2 { get; init; }
    public string EventArgs2 { get; init; } = "";
    public GuideLaunchEvent EventType3 { get; init; }
    public string EventArgs3 { get; init; } = "";
}

[GameTable("C_GuideStepTable.json", Root = "C_GuideStepTable")]
public sealed record CGuideStepTable : TableRow
{
    public uint Id { get; init; }
    public uint GuideInstanceId { get; init; }
    public bool KeyStopStep { get; init; }
}
