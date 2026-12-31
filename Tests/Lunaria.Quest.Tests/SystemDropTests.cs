using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class SystemDropTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void MissingDropsAreOptionalUntilRequired()
    {
        var drops = Catalog(new PDropTableSystem { Id = 1, FixedDrop = ["11201003=2"] });

        Assert.Null(drops.FixedRewards(2));
        Assert.Throws<ResourceException>(() => drops.RequireFixedRewards(2));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void UnresolvedDropsNeverReturnPartialRewards(bool subDrop, bool randomGroup)
    {
        var drops = Catalog(new PDropTableSystem {
            Id = 1, FixedDrop = ["not-a-reward"],
            SubDrops = subDrop ? [2] : [], DropGroupId = randomGroup ? [2] : []
        });

        Assert.Null(drops.FixedRewards(1));
        Assert.Throws<ResourceException>(() => drops.RequireFixedRewards(1));
    }

    [Fact]
    public void EmptyDropsRemainDistinctFromMissingDrops()
    {
        var drops = Catalog(new PDropTableSystem { Id = 1 });

        Assert.NotNull(drops.FixedRewards(1));
        Assert.Empty(drops.FixedRewards(1)!);
        Assert.Throws<ResourceException>(() => drops.RequireFixedRewards(1));
    }

    [Fact]
    public void MalformedFixedRewardsStillThrow()
    {
        var drops = Catalog(new PDropTableSystem { Id = 1, FixedDrop = ["not-a-reward"] });

        Assert.Throws<ResourceException>(() => drops.FixedRewards(1));
        Assert.Throws<ResourceException>(() => drops.RequireFixedRewards(1));
    }

    [Fact]
    public void CurrencyAliasesResolveOnlyWhenRequired()
    {
        var alias = (uint)MoneyType.BindDiamond;
        Assert.False(fixture.Data.Items.Exists(alias));
        var item = fixture.Data.Items.CurrencyItemFor((int)MoneyType.BindDiamond)!.Value;
        var drops = Catalog(new PDropTableSystem { Id = 1, FixedDrop = [$"{alias}=3"] });

        Assert.Equal(new ItemGrant(alias, 3), Assert.Single(drops.FixedRewards(1)!));
        Assert.Equal(new ItemGrant(item, 3), Assert.Single(drops.RequireFixedRewards(1)));
    }

    [Fact]
    public void OptionalReadersLeaveItemValidationToCallers()
    {
        const uint unknown = int.MaxValue;
        Assert.False(fixture.Data.Items.Exists(unknown));
        var drops = Catalog(new PDropTableSystem { Id = 1, FixedDrop = [$"{unknown}=1"] });

        Assert.Equal(new ItemGrant(unknown, 1), Assert.Single(drops.FixedRewards(1)!));
        Assert.Throws<ResourceException>(() => drops.RequireFixedRewards(1));
    }

    private SystemDropAssets Catalog(PDropTableSystem row) => new([row], fixture.Data.Items);
}
