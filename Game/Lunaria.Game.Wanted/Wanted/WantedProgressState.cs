using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Wanted;

public sealed record WantedMembership(uint Id, uint Points, IReadOnlyList<uint> Nodes);

public sealed record WantedProgressState
{
    public IReadOnlyList<WantedMembership> Memberships { get; init; } = [];
    public long Week { get; init; }
    public uint CreditGroup { get; init; }
    public uint WeeklyCredit { get; init; }
    public IReadOnlyList<uint> Claimed { get; init; } = [];
    public IReadOnlyList<WantedDropSelection> ChooseDrops { get; init; } = [];
    public IReadOnlyDictionary<uint, WantedSwitchValue> Switches { get; init; } = new Dictionary<uint, WantedSwitchValue>();
}
