using Lunaria.Game.Equipment;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

/// <summary>The client shows and fights with level + extra_level, and never adds the enchantments of owned characters itself.</summary>
[Collection("quest-gameplay")]
public sealed class EnchantSkillLevelTests(QuestGameplayFixture fixture)
{
    private const ulong Main = 900001;
    private const uint MainTid = 72500019;
    private const uint AttackUp = 5;
    private const uint FirstMethodUp = 18;
    private const uint AllMethodsUp = 22;

    private Player WithEquipment(ulong owner, params EquipmentEnchant[] enchants)
    {
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();
        player.Equipment.Load([new EquipmentState {
            Uid = Main, Tid = MainTid, OwnerUid = owner, Refinements = [0], Enchants = enchants
        }], _ => 80, player.Guid);
        player.DrainGameplayChanges();
        return player;
    }

    private ulong Lead() => WithEquipment(0).Characters.All[0].InstId;

    private static uint[] Extra(Player player, ulong id) =>
        [.. Enumerable.Range(1, 5).Select(node => player.Skills.TalentsOf(id).Node((uint)node).ExtraLevel)];

    [Fact]
    public void WearingAnEnchantedPieceRaisesItsSkillsAndTellsTheClient()
    {
        var id = Lead();
        var player = WithEquipment(0, new EquipmentEnchant(AllMethodsUp, 2), new EquipmentEnchant(FirstMethodUp, 0), new EquipmentEnchant(AttackUp, 4));

        Assert.Equal(0, player.WearEquipment(Main, id).Result);

        // Level 2 has factor 30000, so +1 becomes +3. Node 5 is the Method that no enchantment raises.
        Assert.Equal([4u, 3u, 3u, 3u, 0u], Extra(player, id));
        var sent = player.DrainGameplayChanges().OfType<SCTalentLevelChangedNtf>().ToArray();
        Assert.All(sent, change => Assert.Equal(id, change.InstId));
        Assert.Equal([(1u, 4u), (2u, 3u), (3u, 3u), (4u, 3u)],
            sent.Select(change => (change.NodeInfo.NodeId, change.NodeInfo.ExtraLevel)).Order());
    }

    [Fact]
    public void RemovingThePieceRemovesTheBonus()
    {
        var id = Lead();
        var player = WithEquipment(0, new EquipmentEnchant(AllMethodsUp, 0));
        Assert.Equal(0, player.WearEquipment(Main, id).Result);
        Assert.Equal([1u, 1u, 1u, 1u, 0u], Extra(player, id));
        player.DrainGameplayChanges();

        Assert.Equal(0, player.UnwearEquipment(Main, id).Result);

        Assert.Equal([0u, 0u, 0u, 0u, 0u], Extra(player, id));
        Assert.Equal(4, player.DrainGameplayChanges().OfType<SCTalentLevelChangedNtf>().Count(change => change.NodeInfo.ExtraLevel == 0));
    }

    [Fact]
    public void SaveWithoutTheBonusGetsItAtLogin()
    {
        var id = Lead();
        var saved = RoleSaveMapper.Capture(WithEquipment(id, new EquipmentEnchant(AllMethodsUp, 1)));
        var player = new Player(1, fixture.Data);
        player.GrantStarterState();

        RoleSaveMapper.Apply(player, saved);

        Assert.All(player.Skills.TalentInfos().Single(info => info.InstId == id).Nodes, node => Assert.Equal(2u, node.ExtraLevel));
        Assert.Equal([2u, 2u, 2u, 2u, 0u], Extra(player, id));
    }
}
