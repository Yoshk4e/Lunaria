namespace Lunaria.Game.Resources.Tables;

public enum CaseType : uint { Main = 1, Side = 2, Deduction = 3, Region = 4 }
public enum CaseStageAdvanceType : uint { Auto = 1, Task = 2, Publish = 3, AutoClue = 4 }
public enum CaseEndingType : uint { None = 0, Real = 1, Fake = 2 }
public enum CaseCluePutType : uint { Manual = 1, Auto = 2 }
public enum CaseClueSourceType : uint { External = 1, System = 2 }

[GameTable("C_CaseClueUITable.json", Root = "C_CaseClueUITable")]
public sealed record CCaseClueUITable : TableRow
{
    public uint Id { get; init; }
    public List<uint> NodeId { get; init; } = [];
}

[GameTable("C_CaseStageCluePlacement.json", Root = "C_CaseStageCluePlacement")]
public sealed record CCaseStageCluePlacement : TableRow
{
    public uint Id { get; init; }
    public uint CaseId { get; init; }
    public uint StageId { get; init; }
    public uint ClueId { get; init; }
    public uint NodeId { get; init; }
    public uint Order { get; init; }
}

[GameTable("C_CaseStageTable.json", Root = "C_CaseStageTable")]
public sealed record CCaseStageTable : TableRow
{
    public uint Id { get; init; }
    public uint ServerStageId { get; init; }
    public uint StagePerformId { get; init; }
    public bool CaseBoardIsLock { get; init; }
}

[GameTable("C_CaseUITable.json", Root = "C_CaseUITable")]
public sealed record CCaseUITable : TableRow
{
    public uint Id { get; init; }
    public uint InitialPerformId { get; init; }
    public uint AcceptPerformId { get; init; }
}

[GameTable("C_CaseConclusionAddButton.json", Root = "C_CaseConclusionAddButton")]
public sealed record CCaseConclusionAddButton : TableRow
{
    public uint Id { get; init; }
    public uint NodeId { get; init; }
    public List<ulong> ClueIdList { get; init; } = [];
}

[GameTable("C_CasePerform.json", Root = "C_CasePerform")]
public sealed record CCasePerform : TableRow
{
    public uint Id { get; init; }
}
