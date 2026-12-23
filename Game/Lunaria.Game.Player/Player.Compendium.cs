using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    internal void OnMemoryItemAcquired(uint item, uint count)
    {
        RecordCompendiumAcquisition([item]);

        if (assets.Memories.Districts.Any(row => row.SubmitItemGroup.Contains(item)))
            _changes.Add(new SCUrbanMemoryObtainItemNtf { ItemId = item, Count = count });
    }

    private void ReconcileCompendium()
    {
        var owned = assets.Memories.Entries.Where(row => row.ContentType == CompendiumKind.Book)
            .SelectMany(row => row.ContentParam).Where(item => OwnedItemCount(item) > 0)
            .Concat(Equipment.All.Select(row => row.Tid));
        RecordCompendiumAcquisition(owned);
    }

    internal void RecordCompendiumAcquisition(IEnumerable<uint> ids)
    {
        var changed = Memories.RecordAcquired(ids);

        if (changed.Count > 0)
            _changes.Add(new SCCompendiumDataUpdateNotify { CompendiumList = { changed.Select(ToCompendiumInfo) } });
    }

    private CompendiumInfo ToCompendiumInfo(uint id) => new() { CompendiumId = id, UnlockState = Memories.EntryState(id) };

    public SCCompendiumGetData CompendiumData()
    {
        using var operation = BeginOperation();
        ReconcileCompendium();

        return new() {
            CompendiumList = { assets.Memories.Entries.OrderBy(row => row.Id).Select(row => ToCompendiumInfo(row.Id)) },
            AwardClaimed = { Memories.Save.ClaimedAwards }
        };
    }

    public SCCompendiumAwardClaim ClaimCompendiumAward(uint id)
    {
        using var operation = BeginOperation();
        ReconcileCompendium();
        var reply = new SCCompendiumAwardClaim { AwardId = id };
        var award = assets.Memories.Award(id);

        reply.Result = award is null ?
            (int)EnmTextCode.EnmTextInvalidArgs :
            Memories.Save.ClaimedAwards.Contains(id) ?
                (int)EnmTextCode.EnmTextCompendiumAwardAlreadyClaimed :
                Memories.Collected(award.CompendiumId) < award.Target ?
                    (int)EnmTextCode.EnmTextCompendiumAwardNotReach :
                    Memories.Save.ClaimedAwards.Count >= (int)EnmSizeLimit.MaxCompendiumAwardClaimedLen ?
                        (int)EnmTextCode.EnmTextCompendiumAwardClaimedFull :
                        0;
        if (reply.Result == 0) DeliverCompendiumAwards([id]);
        return reply;
    }

    public SCCompendiumAwardClaimAll ClaimCompendiumAwards(uint type)
    {
        using var operation = BeginOperation();
        ReconcileCompendium();
        var kind = (CompendiumKind)type;
        var reply = new SCCompendiumAwardClaimAll();

        if (!assets.Memories.HasType(kind)) reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
        else
        {
            var ids = assets.Memories.Awards(kind).Where(row => !Memories.Save.ClaimedAwards.Contains(row.Id)
                                                                && Memories.Collected(kind) >= row.Target).Select(row => row.Id).ToArray();

            if (ids.Length == 0) reply.Result = (int)EnmTextCode.EnmTextCompendiumAwardNotReach;
            else if (Memories.Save.ClaimedAwards.Count + ids.Length > (int)EnmSizeLimit.MaxCompendiumAwardClaimedLen)
                reply.Result = (int)EnmTextCode.EnmTextCompendiumAwardClaimedFull;
            else
            {
                DeliverCompendiumAwards(ids);
                reply.AwardClaimed.AddRange(ids);
            }
        }
        return reply;
    }

    private void DeliverCompendiumAwards(IReadOnlyList<uint> ids)
    {
        Memories.ClaimAwards(ids);
        var delivery = GrantRewards(ids.SelectMany(assets.Memories.CompendiumRewards), EnmItemReason.EnmItemChangeCompendiumAwardClaim);
        foreach (var message in delivery.Presentation) _changes.Add(message);
    }
}
