using Google.Protobuf;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player.Managers;

public sealed record BalatroInventoryState(BalatroItemType Type, uint Id, uint Count, BalatroEdition Edition, bool Eternal)
{
    public BalatroInventoryItem ToProto() => new() {
        ItemType = (uint)Type, ItemId = Id, Count = Count, Edition = (uint)Edition, IsEternal = Eternal
    };

    public static BalatroInventoryState FromProto(BalatroInventoryItem item) =>
        new((BalatroItemType)item.ItemType, item.ItemId, item.Count, (BalatroEdition)item.Edition, item.IsEternal);
}

public sealed record BalatroShopState(BalatroItemType Type, uint Id, bool Sold, BalatroEdition Edition, bool Eternal)
{
    public BalatroShopItem ToProto() => new() {
        ItemType = (uint)Type, ItemId = Id, IsSold = Sold, Edition = (uint)Edition, IsEternal = Eternal
    };

    public static BalatroShopState FromProto(BalatroShopItem item) =>
        new((BalatroItemType)item.ItemType, item.ItemId, item.IsSold, (BalatroEdition)item.Edition, item.IsEternal);
}

public sealed record BalatroRunState
{
    public ulong RunUid { get; init; }
    public EnmBalatroRunStatus Status { get; init; }
    public uint Seed { get; init; }
    public uint LevelId { get; init; }
    public uint RoundIndex { get; init; }
    public ulong BlindUid { get; init; }
    public EnmBalatroBlindStatus BlindStatus { get; init; }
    public int Gold { get; init; }
    public IReadOnlyList<BalatroInventoryState> Inventory { get; init; } = [];
    public IReadOnlyList<byte> ClientSnapshot { get; init; } = [];
    public IReadOnlyList<BalatroShopState> Shop { get; init; } = [];
    public uint RefreshCount { get; init; }
    public bool FirstPlay { get; init; }

    public BalatroRunInfo ToProto() => new() {
        RunUid = RunUid, RunStatus = (uint)Status, Seed = Seed, LevelId = LevelId, RoundIndex = RoundIndex,
        BlindUid = BlindUid, BlindStatus = (uint)BlindStatus, Gold = Gold, Inventory = { Inventory.Select(item => item.ToProto()) },
        ClientSnapshot = ByteString.CopyFrom(ClientSnapshot.ToArray()), ShopItems = { Shop.Select(item => item.ToProto()) },
        ShopRefreshCount = RefreshCount, IsFirstPlay = FirstPlay
    };

    public static BalatroRunState FromProto(BalatroRunInfo run) => new() {
        RunUid = run.RunUid, Status = (EnmBalatroRunStatus)run.RunStatus, Seed = run.Seed, LevelId = run.LevelId,
        RoundIndex = run.RoundIndex, BlindUid = run.BlindUid, BlindStatus = (EnmBalatroBlindStatus)run.BlindStatus,
        Gold = run.Gold, Inventory = run.Inventory.Select(BalatroInventoryState.FromProto).ToArray(),
        ClientSnapshot = run.ClientSnapshot.ToByteArray(),
        Shop = run.ShopItems.Select(BalatroShopState.FromProto).ToArray(), RefreshCount = run.ShopRefreshCount, FirstPlay = run.IsFirstPlay
    };
}
