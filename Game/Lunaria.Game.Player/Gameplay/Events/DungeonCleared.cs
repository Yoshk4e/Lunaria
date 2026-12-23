namespace Lunaria.Game.Player.Gameplay;

public readonly record struct DungeonCleared(
    ulong DungeonId,
    uint Count = 1,
    bool FirstClear = false,
    IReadOnlyList<ulong>? Members = null
) : IGameplayEvent;
