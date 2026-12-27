using System.Text.Json;
using Lunaria.Game.Player;
using Lunaria.Game.Player.Managers;
using Lunaria.Game.Player.Persistence.Saves;
using Lunaria.Game.Resources;
using Lunaria.Game.Resources.Tables;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class CharacterSkinTests(QuestGameplayFixture fixture)
{
    private const uint Ashley = 1501;
    private const uint AshleySkin = 101501001;
    private const uint AshleyToken = 22315011;
    private const uint AshleyIcon = 22210028;
    private const uint AshleyDefault = 101501000;
    private const uint AshleyOtherSkin = 101501002;
    private const uint AshleyOtherToken = 22315012;
    private const uint SkinDot = (uint)ServerRedPoint.CharacterSkinNew;

    [Fact]
    public void NativeTokenUnlocksTheSkinAndItsIconWithOneNotification()
    {
        var player = new Player(1, fixture.Data);
        Assert.DoesNotContain(player.RedPointData().DynamicRedPointList, row => row.RedPointId == SkinDot);

        player.GrantRewards([new ItemGrant(AshleyToken, 1)], EnmItemReason.EnmItemChangeNormal);

        Assert.Contains(AshleySkin, player.Characters.RosterData().UnlockedSkinIds);
        Assert.Equal(0u, player.Bag.CountOf(AshleyToken));
        Assert.Contains(new ProfileUnlock(ProfileCosmetic.HeadIcon, AshleyIcon), player.Profiles.State.Unlocks);
        var updates = player.DrainGameplayChanges();
        Assert.Equal(AshleySkin, Assert.Single(Assert.Single(updates.OfType<SCCharacterSkinUnlockNtf>()).UnlockedSkinIds));
        Assert.Contains(updates.OfType<SCRedPointUpdateNotify>().SelectMany(update => update.UpdatedDynamicRedPointList),
            row => row.RedPointId == SkinDot && row.BussinessIds.SequenceEqual([(ulong)AshleySkin]));

        player.GrantRewards([new ItemGrant(AshleyToken, 1)], EnmItemReason.EnmItemChangeNormal);
        Assert.Equal(1u, player.Bag.CountOf(AshleyToken));
        Assert.Empty(player.DrainGameplayChanges().OfType<SCCharacterSkinUnlockNtf>());
    }

    [Fact]
    public void EquippingChecksOwnershipAndSurvivesReconnectWithTheBadgeDismissed()
    {
        var player = new Player(1, fixture.Data);
        var ashley = player.Characters.Add(player.Guid, Ashley).InstId;
        var other = player.Characters.Add(player.Guid, 1001).InstId;

        Assert.Equal((int)EnmTextCode.EnmTextCharacterSkinNotUnlock, player.ChangeCharacterSkin(ashley, AshleySkin).Result);
        player.GrantRewards([new ItemGrant(AshleyToken, 1)], EnmItemReason.EnmItemChangeNormal);
        Assert.Equal((int)EnmTextCode.EnmTextCharacterSkinNotExist, player.ChangeCharacterSkin(other, AshleySkin).Result);
        Assert.Equal(0, player.ChangeCharacterSkin(ashley, AshleySkin).Result);
        Assert.Equal(AshleySkin, player.Characters.RosterData().List.Single(row => row.InstId == ashley).SkinId);
        Assert.Contains(player.RedPointData().DynamicRedPointList, row => row.RedPointId == SkinDot);
        player.MarkRedPointsRead(new() {
            MarkDynamicReadList = { new DynamicRedPointData { RedPointId = SkinDot, BussinessIds = { AshleySkin } } }
        });

        var json = JsonSerializer.Serialize(RoleSaveMapper.Capture(player), SaveJson.Options);
        var restored = new Player(1, fixture.Data);
        restored.Characters.Load(player.Characters.All);
        RoleSaveMapper.Apply(restored, RoleSaveMigrations.Read(json));

        Assert.Equal(AshleySkin, restored.Characters.EquippedSkin(ashley));
        Assert.Contains(AshleySkin, restored.Characters.RosterData().UnlockedSkinIds);
        Assert.DoesNotContain(restored.RedPointData().DynamicRedPointList, row => row.RedPointId == SkinDot);
        var reset = restored.ChangeCharacterSkin(ashley, AshleyDefault);
        Assert.Equal(0, reset.Result);
        Assert.Equal(0u, reset.SkinId);
    }

    [Fact]
    public void APreviouslyStoredTokenCanBeUsedToUnlockTheSkin()
    {
        var player = new Player(1, fixture.Data);
        player.Bag.Add(AshleyOtherToken, 1);

        var result = player.UseItem(AshleyOtherToken, 1, []);

        Assert.Equal(0, result.Code);
        Assert.Contains(AshleyOtherSkin, player.Characters.RosterData().UnlockedSkinIds);
        Assert.Equal(0u, player.Bag.CountOf(AshleyOtherToken));
    }
}
