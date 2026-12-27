using System.Text.Json;
using System.Text.Json.Nodes;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class ChargeOrderTests(QuestGameplayFixture fixture)
{
    private const uint SmallPack = 100001;
    private const uint NextPack = 100002;

    private Player Role()
    {
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantRewards([new ItemGrant(fixture.Data.Items.CurrencyItemFor((int)MoneyType.BindDiamond)!.Value, 5000)],
            EnmItemReason.EnmItemChangeGm);
        return player;
    }

    [Fact]
    public void RepeatedRequestIsDeliveredOnce()
    {
        var player = Role();
        Assert.NotNull(player.BuyChargeGoods(SmallPack, 1).Delivery);

        var repeated = player.BuyChargeGoods(SmallPack, 1);
        Assert.Equal(0, repeated.Code);
        Assert.Null(repeated.Delivery);
        Assert.NotEqual(0, player.BuyChargeGoods(NextPack, 1).Code);
    }

    [Fact]
    public void RequestNumbersStartOverInANewSession()
    {
        var player = Role();
        Assert.NotNull(player.BuyChargeGoods(SmallPack, 1).Delivery);
        Assert.NotNull(player.BuyChargeGoods(SmallPack, 2).Delivery);

        // Saves written by older builds still hold the receipts of previous sessions.
        var save = JsonNode.Parse(JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options))!.AsObject();
        save["charge_receipts"] = JsonNode.Parse("""[{"RequestId":1,"GoodsId":100001,"Currency":"GEM","Price":60}]""");

        var next = Role();
        next.LoadChargePurchases(RoleSaveMigrations.Read(save.ToJsonString()).ChargePurchases);
        Assert.False(next.IsFirstChargeOf(SmallPack));
        Assert.NotNull(next.BuyChargeGoods(SmallPack, 1).Delivery);
        Assert.NotNull(next.BuyChargeGoods(NextPack, 2).Delivery);
    }
}
