namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public bool IsSystemUnlocked(uint systemType) =>
        GlobalEvents.SystemUnlocked(systemType, CurrentGlobalProgress);

    public IReadOnlyList<uint> UnlockedSystems() =>
        GlobalEvents.Systems(CurrentGlobalProgress);
}
