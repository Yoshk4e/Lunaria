using Lunaria.Common.Tracking;
using Google.Protobuf;
using Lunaria.Game.Player.Gameplay;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private readonly PlayerChanges _changes = new();
    [Untracked]
    private GameplayEventDispatcher? _gameplay;

    private GameplayEventDispatcher Gameplay
    {
        get
        {
            if (_gameplay is not null) return _gameplay;

            var dispatcher = new GameplayEventDispatcher(this, _changes);
            var progress = new ProgressionHooks();
            var sync = new SyncHooks();
            var temporaryTeams = new TemporaryTeamHooks();
            dispatcher.Register<TaskProgressed>(temporaryTeams);
            dispatcher.Register<RoleLoggedIn>(temporaryTeams);
            dispatcher.Register<HousePurchased>(progress);
            dispatcher.Register<HouseUpgraded>(progress);
            dispatcher.Register<MotiveAcquired>(progress);
            dispatcher.Register<ItemAcquired>(progress);
            dispatcher.Register<ItemUsed>(progress);
            dispatcher.Register<StaminaSpent>(progress);
            dispatcher.Register<DungeonCleared>(progress);
            dispatcher.Register<WantedCleared>(progress);
            dispatcher.Register<CollectionGathered>(progress);
            dispatcher.Register<ObservationCompleted>(progress);
            dispatcher.Register<TeleportUnlocked>(progress);
            dispatcher.Register<SubRegionVisited>(progress);
            dispatcher.Register<CharacterLeveled>(progress);
            dispatcher.Register<TeamLevelChanged>(progress);
            dispatcher.Register<RoleLoggedIn>(progress);
            dispatcher.Register<AttendanceChanged>(progress);
            dispatcher.Register<CreatureAcquired>(progress);
            dispatcher.Register<CharactersAcquired>(progress);
            dispatcher.Register<BattleCompleted>(progress);
            dispatcher.Register<TaskProgressed>(progress);
            dispatcher.Register<WalletChanged>(sync);
            dispatcher.Register<BagChanged>(sync);
            dispatcher.Register<StaminaSpent>(sync);
            dispatcher.Register<StaminaChanged>(sync);
            dispatcher.Register<SatietyChanged>(sync);
            dispatcher.Register<CooldownStarted>(sync);
            dispatcher.Register<VitalsChanged>(sync);
            dispatcher.Register<TaskProgressed>(sync);
            dispatcher.Register<LiquidChanged>(sync);
            dispatcher.Register<BuffsChanged>(sync);
            dispatcher.Register<CharactersChanged>(sync);
            dispatcher.Register<CharacterLeveled>(sync);
            dispatcher.Register<CharactersAcquired>(sync);
            dispatcher.Register<BattlePassChanged>(sync);
            dispatcher.Register<CreatureRosterChanged>(sync);
            dispatcher.Register<LevelDataChanged>(sync);
            dispatcher.Register<WantedResourcesChanged>(sync);
            return _gameplay = dispatcher;
        }
    }

    [Untracked]
    private bool _houseListRequested;

    /// <summary>
    /// The client asks for the house list once its house module is ready. Earlier house notifications raise a Lua error
    /// there, and the list carries the same state, so they are dropped until then.
    /// </summary>
    public void AcceptHouseNotifications() => _houseListRequested = true;

    private void HoldHouseNotifications()
    {
        _houseListRequested = false;
        _houseShopRequested = false;
    }

    public IReadOnlyList<IMessage> DrainGameplayChanges()
    {
        if (RedPoints.HasAdvertised)
        {
            RefreshRedPoints();
            foreach (var update in RedPoints.DrainNotifications()) _changes.Add(update);
        }

        var changes = _changes.Drain();
        return _houseListRequested
            ? changes
            : changes.Where(change => change is not (SCUpdateHouseInfoNtf or SCHouseSysChangeNtf)).ToArray();
    }

    public void CompleteRoleLogin()
    {
        using var operationTime = BeginOperation();
        _changes.Clear();
        Bag.DrainChanged();
        Wallet.DrainChanged();
        Motives.ClearPendingChanges();
        Equipment.ClearPendingChanges();
        _syncedLevelData = LevelData();
        Gameplay.Publish(new RoleLoggedIn());
    }

    public int UnlockTeleport(ulong pointId)
    {
        using var operationTime = BeginOperation();
        var known = Map.UnlockedTeleports.Contains(pointId);
        var code = Map.UnlockTeleport(pointId);
        if (code == 0 && !known) Gameplay.Publish(new TeleportUnlocked(pointId));
        return code;
    }

    public bool SyncLocation(ulong mapId, (int X, int Y, int Z) position)
    {
        using var operationTime = BeginOperation();
        if (!Map.SyncLocation(mapId, position)) return false;
        if (RegionProgress.Visit(Map.MapId)) Gameplay.Publish(new SubRegionVisited(Map.MapId));
        return true;
    }

    public int UnlockSavepoint(ulong pointId)
    {
        using var operationTime = BeginOperation();
        var code = Map.UnlockSavepoint(pointId);
        return code;
    }

}
