namespace Lunaria.Game.Resources.Tables;

[GameTable("C_AffinityInviteLocation.json", Root = "C_AffinityInviteLocation")]
public sealed record CAffinityInviteLocation : TableRow
{
    public uint Id { get; init; }
    public string FirstTimeScenarioIds { get; init; } = "";
    public string ScenarioIds { get; init; } = "";
}

[GameTable("P_AffinityCharacterTask.json", Root = "P_AffinityCharacterTask")]
public sealed record PAffinityCharacterTask : TableRow
{
    public uint Id { get; init; }
    public uint TaskId { get; init; }
}

public enum LetterTrigger
{
    Task = 1,
    TaskStep,
    TaskReceived,
    Achievement,
    Affinity,
    WorldLevel,
    PreviousLetter,
    ReplyOption
}

public enum LetterOptionType
{
    Text = 1,
    Item,
    AffinityItem
}

public enum LetterReplyEffect
{
    None,
    Affinity,
    Task
}

[GameTable("P_Letters.json", Root = "P_Letters")]
public sealed record PLetters : TableRow
{
    public uint Id { get; init; }
    public LetterTrigger Event { get; init; }
    public List<ulong> TriggerIntArgs { get; init; } = [];
    public string TriggerStrArgs { get; init; } = "";
    public uint Delay { get; init; }
    public uint ReplyTemp { get; init; }
    public List<string> Reward { get; init; } = [];
}

[GameTable("P_Letter_ReplyContent.json", Root = "P_Letter_ReplyContent")]
public sealed record PLetterReplyContent : TableRow
{
    public uint Id { get; init; }
    public uint TempId { get; init; }
    public uint OptionId { get; init; }
    public LetterOptionType OptionType { get; init; }
    public List<string> CommitItem { get; init; } = [];
    public LetterReplyEffect Event { get; init; }
    public List<uint> TriggerIntArgs { get; init; } = [];
}
