using Lunaria.Game.Gacha;
using Lunaria.Game.Player.Gameplay;
using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    private RewardDelivery DeliverGachaRewards(IReadOnlyList<PullOutcome> outcomes, EnmItemReason reason)
    {
        var grants = new List<ItemGrant>();
        var newcomers = new List<CharacterData>();
        var seenMotives = Motives.All.Select(motive => motive.ItemId).ToHashSet();
        var results = new SCPreciousAwardShowNtf { Source = reason };

        foreach (var outcome in outcomes)
        {
            var shown = new PreciousAward { ItemId = outcome.ItemId };

            if (assets.Items.CharacterOf(outcome.ItemId) is {} character && character != 0)
                GrantGachaCharacter(character, outcome, shown, grants, newcomers);
            else
            {
                shown.IsNew = seenMotives.Add(outcome.ItemId);
                grants.Add(new ItemGrant(outcome.ItemId, 1));
                grants.Add(assets.Gacha.Bonuses.MotiveBonus(outcome.Rarity));
            }
            results.Items.Add(shown);
        }
        var delivery = GrantRewards(grants, reason);
        if (newcomers.Count > 0) Gameplay.Publish(new CharactersAcquired(newcomers));

        return delivery with {
            Newcomers = [.. delivery.Newcomers, .. newcomers],
            Presentation = [.. delivery.Presentation.Where(message => message is not SCPreciousAwardShowNtf), results]
        };
    }

    private void GrantGachaCharacter(
        uint id,
        PullOutcome outcome,
        PreciousAward shown,
        List<ItemGrant> grants,
        List<CharacterData> newcomers
    )
    {
        var bonuses = assets.Gacha.Bonuses;
        var character = Characters.InstanceOf(id);
        var traitItem = assets.Constellations.CostItem(id);

        var knownCopies = character is null ?
            0u :
            checked(1 + (uint)Math.Min(bonuses.DuplicateTraitLimit,
                Bag.CountOf(traitItem) + (ulong)Skills.ConstellationLevel(character.InstId)));
        var copies = Gacha.RecordCharacterCopy(id, knownCopies);
        shown.IsNew = character is null;

        if (character is null)
        {
            var added = Characters.Add(Guid, id);
            if (!added.Ok) throw new InvalidOperationException($"validated gacha character {id} could not be granted: {added.Code}");

            newcomers.Add(Characters.ToCharacterData(Characters.Get(added.InstId)!));
        }
        var rewards = bonuses.CharacterRewards(outcome.Rarity, copies, traitItem);
        grants.AddRange(rewards);
        if (shown.IsNew) return;

        shown.RepeatConvert.AddRange(rewards.Select(item => new ItemIdCount { ItemId = item.ItemId, Count = item.Count }));
    }
}
