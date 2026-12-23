namespace Lunaria.Game.Resources.Tables;

public enum HorseTrackType
{
    Normal = 1,
    Task = 2
}

[GameTable("P_HorseRaceTrack.json", Root = "P_HorseRaceTrack")]
public sealed record PHorseRaceTrack : TableRow
{
    public ulong Id { get; init; }
    public HorseTrackType TrackType { get; init; }
    public List<string> Reward1st { get; init; } = [];
    public List<string> Reward2nd { get; init; } = [];
    public List<string> Reward3rd { get; init; } = [];
    public ulong RuleId { get; init; }
    public ulong MapId { get; init; }
    public List<string> ReplayReward { get; init; } = [];
    public uint ReplayRiskCost { get; init; }
    public uint MinFinishTime { get; init; }
}

[GameTable("P_HorseRaceConstConfig.json", Root = "P_HorseRaceConstConfig")]
public sealed record PHorseRaceConstConfig : TableRow
{
    public uint Id { get; init; }
    public string Key { get; init; } = "";
    public string Value { get; init; } = "";
}

[GameTable("C_HorseRacingTable.json", Root = "C_HorseRacingTable")]
public sealed record CHorseRacingTable : TableRow
{
    public uint Id { get; init; }
    public List<uint> AccompanyNpcIds { get; init; } = [];
}

[GameTable("C_HorseRaceTrack.json", Root = "C_HorseRaceTrack")]
public sealed record CHorseRaceTrack : TableRow
{
    public ulong Id { get; init; }
    public string DefaultRider { get; init; } = "";
}
