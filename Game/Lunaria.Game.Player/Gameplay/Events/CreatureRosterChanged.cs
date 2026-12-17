namespace Lunaria.Game.Player.Gameplay;

public sealed record CreatureRosterChanged(IReadOnlyList<Msg.SilverCreatureInfo> Added) : IGameplayEvent;
