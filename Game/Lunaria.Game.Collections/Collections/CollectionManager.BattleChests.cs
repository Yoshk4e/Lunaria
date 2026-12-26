using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Collections;

public sealed partial class CollectionManager
{
    /// <summary>The client treats object IDs from this value on as dynamic.</summary>
    private const ulong DynamicBeginUid = 1_000_000_000;

    // Reward chests last for the session. They are not part of the save.
    [Untracked] private readonly Dictionary<ulong, CollectionState> _battleChests = [];

    public CollectionState AddBattleChest(ulong battleUid, uint cfg, ulong block, (int X, int Y, int Z) at, DateTimeOffset now)
    {
        var uniq = checked(DynamicBeginUid + battleUid);
        var chest = new CollectionState(uniq, cfg, EnmCollectionStatus.EcsCanCollect, now, block, at.X, at.Y, at.Z);
        _battleChests[uniq] = chest;
        return chest;
    }

    public bool IsBattleChest(ulong uniq) => _battleChests.ContainsKey(uniq);

    public IEnumerable<CollectionState> BattleChests(IReadOnlySet<ulong> blocks) =>
        _battleChests.Values.Where(chest => blocks.Contains(chest.Block)).OrderBy(chest => chest.Uniq);

    private static OneCollectionData ToBattleChestData(CollectionState chest) => new() {
        UniqId = chest.Uniq,
        CfgId = chest.Cfg,
        Status = chest.Status,
        StatusTime = ToStatusTime(chest.StatusTime),
        BlockId = chest.Block,
        // The client drops the chest to the floor and turns it to the player.
        Location = new Vector3Int { X = chest.X, Y = chest.Y, Z = chest.Z },
        Rotation = new Rotator(),
        FromType = EnmCollectionFromType.EcollectFromBattle,
        FromId = chest.Uniq,
        FromLocation = new Vector3Int { X = chest.X, Y = chest.Y, Z = chest.Z }
    };
}
