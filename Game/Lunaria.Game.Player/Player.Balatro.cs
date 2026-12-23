using Google.Protobuf;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCBalatroQueryRsp BalatroData() => Balatro.Query(Houses.System.IntelLevel);

    public SCBalatroStartRsp StartBalatro(uint level)
    {
        using var operation = BeginOperation();
        if (!IsSystemUnlocked((uint)SystemFunction.Balatro)) return new() { Result = (int)EnmTextCode.EnmTextNotUnlock };

        var code = Balatro.CheckStart(level, Houses.System.IntelLevel);

        return code != 0 ?
            new() { Result = code } :
            new() { RunInfo = Balatro.Start(level, Guid.Next(), checked((uint)RandomSources.Loot.Next(1, int.MaxValue))) };
    }

    public SCBalatroBlindStartRsp StartBalatroBlind(ByteString snapshot)
    {
        using var operation = BeginOperation();
        var code = Balatro.BeginBlind(snapshot, Guid.Next());
        return new() { Result = code, BlindUid = code == 0 ? Balatro.Run!.BlindUid : 0 };
    }

    public SCBalatroBlindEndRsp FinishBalatroBlind(CSBalatroBlindEndReq request)
    {
        using var operation = BeginOperation();
        var code = Balatro.FinishBlind(request, RandomSources.Loot);
        if (code == 0) RefreshBalatroRunProgress();
        return new() { Result = code, RunInfo = Balatro.Run };
    }

    public SCBalatroShopBuyRsp BuyBalatroItem(uint index)
    {
        using var operation = BeginOperation();
        var code = Balatro.Buy(index);
        if (code == 0) RefreshBalatroRunProgress();
        return new() { Result = code, RunInfo = Balatro.Run };
    }

    public SCBalatroShopRefreshRsp RefreshBalatroShop()
    {
        using var operation = BeginOperation();
        return new() { Result = Balatro.RefreshShop(RandomSources.Loot), RunInfo = Balatro.Run };
    }

    public SCBalatroShopSyncInventoryRsp SyncBalatroInventory(IReadOnlyList<BalatroInventoryItem> inventory)
    {
        using var operation = BeginOperation();
        var code = Balatro.SyncInventory(inventory);
        if (code == 0) RefreshBalatroRunProgress();
        return new() { Result = code, RunInfo = Balatro.Run };
    }

    public SCBalatroSyncSnapshotRsp SyncBalatroSnapshot(ByteString snapshot)
    {
        using var operation = BeginOperation();
        var code = Balatro.SyncSnapshot(snapshot);
        if (code == 0) RefreshBalatroRunProgress();
        return new() { Result = code };
    }

    public SCBalatroUseItemRsp UseBalatroItem(uint type, uint id)
    {
        using var operation = BeginOperation();
        var code = Balatro.Use((BalatroItemType)type, id, RandomSources.Loot);
        if (code == 0) RefreshBalatroRunProgress();
        return new() { Result = code, RunInfo = Balatro.Run };
    }

    public SCBalatroSellItemRsp SellBalatroItem(uint type, uint id)
    {
        using var operation = BeginOperation();
        return new() { Result = Balatro.Sell((BalatroItemType)type, id), RunInfo = Balatro.Run };
    }

    // Quit suspends the run. Abandonment is settled through End with GiveUp.
    public SCBalatroQuitRsp QuitBalatro() => new() { Result = Balatro.Run is null ? (int)EnmTextCode.EnmTextBalatroRunNotActive : 0 };

    public SCBalatroHellContinueRsp ContinueBalatroHell()
    {
        using var operation = BeginOperation();
        return new() { Result = Balatro.ContinueHell(RandomSources.Loot), RunInfo = Balatro.Run };
    }
}
