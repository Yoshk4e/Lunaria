using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class SelectAwardTests(QuestGameplayFixture fixture)
{
    private const uint AssistantFolder = 60200001;
    private const uint MotiveBox = 60200002;
    private const uint PairBox = 60200003;
    private const uint MaterialBox = 60200004;
    private const uint Morgane = 1507;
    private const uint MorganeCard = 11051507;

    [Fact]
    public void AnAssistantFolderGivesTheChosenCharacterThenItsTraitItem()
    {
        var player = PlayerWith(AssistantFolder, 2);
        var traitItem = fixture.Data.Constellations.CostItem(Morgane);

        Assert.Equal(0, player.UseItem(AssistantFolder, 1, [MorganeCard]).Code);
        Assert.NotNull(player.Characters.InstanceOf(Morgane));
        Assert.Equal(0u, player.Bag.CountOf(traitItem));

        Assert.Equal(0, player.UseItem(AssistantFolder, 1, [MorganeCard]).Code);
        Assert.Equal(1u, player.Bag.CountOf(traitItem));
        Assert.Equal(0u, player.Bag.CountOf(MorganeCard));
        Assert.Equal(0u, player.Bag.CountOf(AssistantFolder));
    }

    [Theory]
    [InlineData(MorganeCard, 40u)]
    [InlineData(11051008u, 8u)]
    public void ACharacterCardGivesMindShardsOnceTheTraitsAreFilled(uint card, uint shards)
    {
        var bonuses = fixture.Data.Gacha.Bonuses;
        var player = PlayerWith(card, 1 + 5);
        var character = Assert.Single(player.Characters.All, row => row.CharacterId == card % 10000);
        var traitItem = fixture.Data.Constellations.CostItem(character.CharacterId);
        player.ActivateConstellation(character.InstId, 1);
        Assert.Equal(4u, player.Bag.CountOf(traitItem));

        // One trait is still missing, so two of these three are surplus.
        var before = player.Wallet.Balance(fixture.Data.Items.MoneyTypeOf(bonuses.MindShardItem)!.Value);
        var delivery = player.GrantRewards([new ItemGrant(card, 3)], EnmItemReason.EnmItemChangeMail);

        Assert.Equal(5u, player.Bag.CountOf(traitItem));
        Assert.Equal(before + 2 * shards, player.Wallet.Balance(fixture.Data.Items.MoneyTypeOf(bonuses.MindShardItem)!.Value));
        Assert.Contains(new ItemGrant(bonuses.MindShardItem, 2 * shards), delivery.Credited);
        Assert.Empty(delivery.Undelivered);
    }

    [Fact]
    public void AMotiveBoxGivesTheChosenMotive()
    {
        var player = PlayerWith(MotiveBox, 1);

        Assert.Equal(0, player.UseItem(MotiveBox, 1, [12055002]).Code);

        Assert.Equal(12055002u, Assert.Single(player.Motives.All).ItemId);
        Assert.Equal(0u, player.Bag.CountOf(MotiveBox));
    }

    [Fact]
    public void SeveralBoxesMultiplyTheChosenItem()
    {
        var player = PlayerWith(MaterialBox, 10);

        var outcome = player.UseItem(MaterialBox, 10, [11403001]);

        Assert.Equal((0, 10u, 0u), (outcome.Code, outcome.Used, outcome.Remaining));
        Assert.Equal(10u, player.Bag.CountOf(11403001));
    }

    [Fact]
    public void ABoxCanAskForSeveralChoices()
    {
        var player = PlayerWith(PairBox, 1);

        Assert.NotEqual(0, player.UseItem(PairBox, 1, [12350001]).Code);
        Assert.NotEqual(0, player.UseItem(PairBox, 1, [12350001, 12350001]).Code);
        Assert.Equal(1u, player.Bag.CountOf(PairBox));

        Assert.Equal(0, player.UseItem(PairBox, 1, [12350001, 12350004]).Code);
        Assert.Equal((10u, 10u), (player.Bag.CountOf(12350001), player.Bag.CountOf(12350004)));
    }

    [Theory]
    [InlineData(1u, new ulong[0])]
    [InlineData(1u, new ulong[] { 11051011 })]
    [InlineData(1u, new ulong[] { 1 })]
    [InlineData(2u, new ulong[] { MorganeCard })]
    public void AnInvalidChoiceKeepsTheItem(uint count, ulong[] choices)
    {
        var player = PlayerWith(AssistantFolder, 2);

        Assert.NotEqual(0, player.UseItem(AssistantFolder, count, choices).Code);

        Assert.Equal(2u, player.Bag.CountOf(AssistantFolder));
        Assert.Null(player.Characters.InstanceOf(Morgane));
    }

    private Player PlayerWith(uint itemId, uint count)
    {
        var player = new Player(1, fixture.Data);
        player.GrantRewards([new ItemGrant(itemId, count)], EnmItemReason.EnmItemChangeMail);
        player.DrainGameplayChanges();
        return player;
    }
}
