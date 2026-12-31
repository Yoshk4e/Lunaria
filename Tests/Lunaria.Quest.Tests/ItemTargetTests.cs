using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Xunit;

namespace Lunaria.Quest.Tests;

public sealed class ItemTargetTests
{
    [Theory]
    [InlineData(ItemUseType.AddCharacter, 42u, null, null)]
    [InlineData(ItemUseType.AddEquipment, null, 42u, null)]
    [InlineData(ItemUseType.AddMotive, null, null, 42u)]
    [InlineData(ItemUseType.AddStamina, null, null, null)]
    public void TargetsMatchUseType(ItemUseType useType, uint? character, uint? equipment, uint? motive)
    {
        var items = Items(new PItemTable { Id = 1, UseType = (int)useType, Param = [42] });

        Assert.Equal(character, items.CharacterOf(1));
        Assert.Equal(equipment, items.EquipmentOf(1));
        Assert.Equal(motive, items.MotiveOf(1));
    }

    [Theory]
    [InlineData(ItemUseType.AddCharacter)]
    [InlineData(ItemUseType.AddEquipment)]
    [InlineData(ItemUseType.AddMotive)]
    public void MissingParametersHaveNoTarget(ItemUseType useType)
    {
        var items = Items(new PItemTable { Id = 1, UseType = (int)useType });

        Assert.Null(items.CharacterOf(1));
        Assert.Null(items.EquipmentOf(1));
        Assert.Null(items.MotiveOf(1));
    }

    [Fact]
    public void UnknownItemsHaveNoTarget()
    {
        var items = Items(new PItemTable { Id = 1, UseType = (int)ItemUseType.AddCharacter, Param = [42] });

        Assert.Null(items.CharacterOf(2));
        Assert.Null(items.EquipmentOf(2));
        Assert.Null(items.MotiveOf(2));
    }

    [Fact]
    public void FirstParameterIsPreserved()
    {
        var items = Items(new PItemTable { Id = 1, UseType = (int)ItemUseType.AddEquipment, Param = [0, 42] });

        Assert.Equal(0u, items.EquipmentOf(1));
    }

    private static ItemAssets Items(PItemTable row) => new(
        new Dictionary<string, PItemTable> { [row.Id.ToString()] = row },
        new Dictionary<string, PItemTypeTable>(),
        new Dictionary<string, PMoneyTable> { ["1"] = new() { Id = 1, MoneyType = 1 } },
        new Dictionary<string, PCharacterConstConfig>());
}
