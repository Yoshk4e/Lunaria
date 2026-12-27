namespace Lunaria.Game.Resources.Tables;

/// <summary>Collection objects placed in the open world. Id matches the level placement the client binds to.</summary>
[GameTable("P_WorldCollectObjTable.json", Root = "P_WorldCollectObjTable")]
public record PWorldCollectObjTable : TableRow
{
    public ulong Id { get; init; }
    public ulong BlockId { get; init; }
    public uint TemplateId { get; init; }
    public int CollectType { get; init; }
    public float PosX { get; init; }
    public float PosY { get; init; }
    public float PosZ { get; init; }
    public float Direction { get; init; }
    public float Pitch { get; init; }
    public float Roll { get; init; }
    public CollectUnlockType CollectUnlockType { get; init; }

    /// <summary>Patrol cluster, quest step or lock instance, depending on the unlock type.</summary>
    public List<ulong> UnlockParam { get; init; } = [];
}

/// <summary>Client DataEnumTypeConfig.CollectUnlockType.</summary>
public enum CollectUnlockType
{
    None = 0,
    BattleWin = 1,
    TaskStepFinish = 2,
    LockPicking = 3
}
