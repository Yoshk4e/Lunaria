using System.Collections.Immutable;
using Lunaria.Common.Tracking;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private IReadOnlyList<uint> __trackedFavoriteGameplayIds = [];
    [Tracked] public partial IReadOnlyList<uint> FavoriteGameplayIds { get; private set; }
    private IReadOnlyList<uint> __trackedRevealedTextMaskIds = [];
    [Tracked] public partial IReadOnlyList<uint> RevealedTextMaskIds { get; private set; }

    public void LoadClientRecords(IReadOnlyList<uint> favorites, IReadOnlyList<uint> masks)
    {
        favorites = favorites.ToImmutableArray();
        masks = masks.ToImmutableArray();
        if (favorites.Count > (int)EnmSizeLimit.MaxIntelFavoriteNum || favorites.Distinct().Count() != favorites.Count
                                                                    || favorites.Any(id => !assets.ClientRecords.HasGameplay(id)) ||
                                                                    masks.Count > (int)EnmSizeLimit.MaxTextMaskIdNum
                                                                    || masks.Distinct().Count() != masks.Count ||
                                                                    masks.Any(id => assets.ClientRecords.Mask(id) is null))
            throw new InvalidDataException("Invalid saved favorites or text-mask records");

        FavoriteGameplayIds = favorites;
        RevealedTextMaskIds = masks;
    }

    public SCFavoriteGameplayChangeRsp ChangeFavoriteGameplay(uint id, bool add)
    {
        using var operation = BeginOperation();
        var reply = new SCFavoriteGameplayChangeRsp { EntryId = id, IsAdd = add };

        if (!assets.ClientRecords.HasGameplay(id)) reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
        else if (add && !FavoriteGameplayIds.Contains(id) && FavoriteGameplayIds.Count >= (int)EnmSizeLimit.MaxIntelFavoriteNum)
            reply.Result = (int)EnmTextCode.EnmTextIntelFavoriteFull;
        else
            FavoriteGameplayIds =
                add ? FavoriteGameplayIds.Append(id).Distinct().Order().ToImmutableArray()
                    : FavoriteGameplayIds.Where(value => value != id).ToImmutableArray();
        return reply;
    }

    public SCTextMaskAddRsp AddTextMaskRecords(IReadOnlyList<uint> ids)
    {
        using var operation = BeginOperation();

        if (ids.Count > (int)EnmSizeLimit.MaxTextMaskIdNum || ids.Any(id => assets.ClientRecords.Mask(id) is null))
            return new() { Result = (int)EnmTextCode.EnmTextTextMaskIdInvalid };

        if (ids.Any(id => assets.ClientRecords.Mask(id)!.UnlockConditionTableKey.Any(condition =>
                condition != 0 && !IsGlobalConditionMet(condition))))
            return new() { Result = (int)EnmTextCode.EnmTextInvalidArgs };

        var combined = RevealedTextMaskIds.Concat(ids.SelectMany(assets.ClientRecords.MaskGroup)).Distinct().Order().ToArray();
        if (combined.Length > (int)EnmSizeLimit.MaxTextMaskIdNum) return new() { Result = (int)EnmTextCode.EnmTextTextMaskInsertFailed };

        RevealedTextMaskIds = combined.ToImmutableArray();
        return new();
    }
}
