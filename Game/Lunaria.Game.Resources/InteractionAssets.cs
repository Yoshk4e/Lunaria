using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public enum InteractionKind : uint
{
    Puzzle = 0,
    ResetPoint = 1
}

public enum PuzzlePersistState : uint
{
    None = 0,
    Finish = 1
}

[GameTable("P_PuzzleInstanceTable.json", Root = "P_PuzzleInstanceTable")]
public sealed record PPuzzleInstanceTable : TableRow
{
    public uint Id { get; init; }
    public ulong LocatedMapId { get; init; }
}

/// <summary>Where an instance stands. MapId 0 means the tables do not say.</summary>
public sealed record InteractionInstance(ulong MapId, uint TaskType = 0, uint TaskId = 0);

public sealed class InteractionAssets
{
    // Native BuildTaskInstanceUIDInternal packs task, type and index in decimal slots.
    private const ulong TaskInstanceScale = 10000;
    private const ulong TaskTypeScale = 100;
    private const uint PuzzleTaskObjectSystem = 5;
    private readonly Dictionary<ulong, InteractionInstance> _puzzles;
    private readonly MapAssets _maps;

    internal InteractionAssets(GameData data)
    {
        _maps = data.Maps;
        _puzzles = data.PPuzzleInstanceTable.Values.ToDictionary(row => (ulong)row.Id, row => new InteractionInstance(row.LocatedMapId));
        var tasks = data.PTaskPersistentTableQuestMain.Values.Concat<PTaskPersistentTable>(data.PTaskPersistentTablePOIQuest.Values);

        foreach (var row in tasks.Where(row => row.SystemType == PuzzleTaskObjectSystem))
        {
            var id = checked(row.TaskId * TaskInstanceScale + row.TaskType * TaskTypeScale + row.Index);

            if (row.TaskType >= TaskTypeScale || row.Index >= TaskTypeScale || !_puzzles.TryAdd(id, new(row.MapId, row.TaskType, row.TaskId)))
                throw new ResourceException("Puzzle instances", $"Invalid or duplicated task puzzle {row.Id}");
        }
    }

    public InteractionInstance? Instance(InteractionKind kind, ulong id) => kind switch {
        // Puzzles placed in the level exist only in client assets: the table lists two of them. The client holds a solved
        // puzzle, and the quest step behind it, until the server confirms it, so an unlisted id must not be refused.
        InteractionKind.Puzzle => _puzzles.GetValueOrDefault(id) ?? (id <= uint.MaxValue ? new(MapId: 0) : null),
        InteractionKind.ResetPoint when _maps.MapExists(id) => new(id),
        _ => null
    };

    public bool Valid(InteractionKind kind, ulong id, uint state) => id != 0 && Instance(kind, id) is not null
                                                                             && (kind != InteractionKind.Puzzle ||
                                                                                 Enum.IsDefined((PuzzlePersistState)state));
}
