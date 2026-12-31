using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CharacterIconTests(QuestGameplayFixture fixture)
{
    private const uint TutorialTask = 11002;
    private const uint TutorialCharacter = 1004;
    private const int TutorialIcon = 22210003;

    [Fact]
    public void EveryCharacterCardUnlocksItsIcons()
    {
        foreach (var characterId in fixture.Data.Gacha.Banners.SelectMany(banner => banner.FiveStarItems.Concat(banner.FourStarItems))
                     .Select(item => fixture.Data.Items.CharacterOf(item) ?? 0).Where(id => id != 0).Distinct())
        {
            var player = new Player(1, fixture.Data);
            var card = fixture.Data.Items.CharacterCardFor(characterId)!.Value;
            var icons = fixture.Data.Characters.UnlockGainItems(characterId).Select(id => (int)id).Order().ToArray();
            Assert.NotEmpty(icons);

            player.GrantRewards([new ItemGrant(card, 1)], EnmItemReason.EnmItemChangeNormal);

            Assert.Equal(icons, player.Profiles.Unlocked(ProfileCosmetic.HeadIcon));
            Assert.Equal(icons, UnlockedIcons(player));

            player.GrantRewards([new ItemGrant(card, 1)], EnmItemReason.EnmItemChangeNormal);
            Assert.Empty(UnlockedIcons(player));
        }
    }

    [Fact]
    public void APulledCharacterUnlocksItsIcon()
    {
        var tutorial = fixture.Data.Gacha.Tutorial;
        var player = new Player(1, fixture.Data);
        player.Tasks.Load([(1u, TutorialTask, tutorial.StepId, Array.Empty<(ulong, uint, uint)>().AsEnumerable())], []);
        player.GrantRewards(
            [.. fixture.Data.Gacha.Get(tutorial.PoolId)!.Cost(multi: false, _ => ulong.MaxValue)!], EnmItemReason.EnmItemChangeGm);
        player.DrainGameplayChanges();

        Assert.Equal(0, player.DoGacha(tutorial.PoolId, multi: false, player.UtcNow, new Random(1)).Code);

        Assert.NotNull(player.Characters.InstanceOf(TutorialCharacter));
        Assert.Equal([TutorialIcon], UnlockedIcons(player));
    }

    private static int[] UnlockedIcons(Player player) => player.DrainGameplayChanges()
        .OfType<SCProfileHeadIconUnlockNtf>().SelectMany(update => update.UnlockedHeadIconList).Order().ToArray();
}
