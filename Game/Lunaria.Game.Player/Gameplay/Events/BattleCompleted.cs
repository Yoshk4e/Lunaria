namespace Lunaria.Game.Player.Gameplay;

public readonly record struct BattleCompleted(uint BattleId, Msg.EBattleType Type, IReadOnlyList<ulong> Members) : IGameplayEvent;
