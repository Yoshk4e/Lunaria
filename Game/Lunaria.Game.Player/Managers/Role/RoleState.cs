using Lunaria.Game.Player.Persistence;

namespace Lunaria.Game.Player.Managers;

public sealed record RoleState
{
    public long Id { get; init; }
    public long Slot { get; init; }
    public string Name { get; init; } = "";
    public string SecondName { get; init; } = "";
    public int Gender { get; init; }

    public bool Initialized { get; init; }
    public int NameCode { get; init; }
    public long NextRenameTime { get; init; }
    public long NextSecondRenameTime { get; init; }
    public DateTime? LastLoginAt { get; init; }

    public static RoleState FromRow(RoleRow row) => new() {
        Id = row.Id,
        Slot = row.Slot,
        Name = row.Name,
        SecondName = row.SecondName,
        Gender = row.Gender,
        Initialized = row.Initialized,
        NameCode = row.NameCode,
        NextRenameTime = row.NextRenameTime,
        NextSecondRenameTime = row.NextSecondRenameTime,
        LastLoginAt = row.LastLoginAt
    };
}
