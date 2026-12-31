using System.Globalization;
using Google.Protobuf;
using Lunaria.Game.Characters;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class AchievementRuleTests(QuestGameplayFixture fixture)
{
    [Fact]
    public void CatalystGoalCountsDifferentTypesOnOneCharacter()
    {
        const uint catalystGoal = 40101;
        const uint characterId = 1501;
        const uint firstType = 21501018;
        const uint secondType = 21501019;
        const uint sameSecondType = 21501021;
        const uint thirdType = 21501020;
        var player = new Player(1, fixture.Data);
        var character = player.Characters.Add(player.Guid, characterId).InstId;
        player.Progress.QuestGate = _ => true;
        player.Progress.Load(teamLevel: 30, teamExp: 0, satiety: 0, stamina: 0, staminaTickAt: player.UtcNow);
        foreach (var item in new[] { firstType, secondType, sameSecondType, thirdType })
            player.Bag.Add(item, 1);

        var team = CatalystTeam(character, characterId, firstType, secondType, sameSecondType);
        Assert.Equal(0, player.UpdateTeam(team).Result);
        Assert.Equal(0ul, Achievement(player, catalystGoal).FinishTime);

        team = CatalystTeam(character, characterId, firstType, secondType, thirdType);
        Assert.Equal(0, player.UpdateTeam(team).Result);

        Assert.Contains(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            message => message.AchievementId == catalystGoal);
    }

    [Fact]
    public void GiftGoalNeedsAllGiftsOnOneCharacter()
    {
        const uint giftGoal = 50405;
        const uint gift = 21900003;
        const uint goal = 100;
        var player = new Player(1, fixture.Data);
        player.Progress.QuestGate = _ => true;
        var first = player.Characters.Add(player.Guid, 1003).InstId;
        var second = player.Characters.Add(player.Guid, 1004).InstId;
        player.Affinities.Load(new() {
            Characters = [new(first) { TotalGifts = goal - 2 }, new(second) { TotalGifts = goal - 2 }]
        }, uid => player.Characters.Get(uid)?.CharacterId);
        player.Bag.Add(gift, 3);

        Assert.Equal(0, player.GiveAffinityGifts(first, [new(gift, 1)], isInvite: false).Result);
        Assert.Equal(0, player.GiveAffinityGifts(second, [new(gift, 1)], isInvite: false).Result);
        Assert.Equal(0ul, Achievement(player, giftGoal).FinishTime);

        Assert.Equal(0, player.GiveAffinityGifts(first, [new(gift, 1)], isInvite: false).Result);
        Assert.NotEqual(0ul, Achievement(player, giftGoal).FinishTime);
    }

    [Fact]
    public void CompanionGoalTracksEachCharacterInSeconds()
    {
        const uint companionGoal = 50408;
        const uint followAction = 100000;
        const uint firstCharacter = 1003;
        const uint secondCharacter = 1004;
        var clock = new FollowClock();
        var player = new Player(1, fixture.Data, clock);
        var first = player.Characters.Add(player.Guid, firstCharacter).InstId;
        var second = player.Characters.Add(player.Guid, secondCharacter).InstId;

        Assert.Equal(0, player.CompleteAffinityCoupleAction(first, followAction).Result);
        clock.Now += TimeSpan.FromMinutes(30);
        Assert.Equal(0, ReportFollow(player, firstCharacter, 3600));
        Assert.Equal(0, ReportFollow(player, firstCharacter, 3600));
        Assert.Equal(1800ul, Achievement(player, companionGoal).Progress);

        Assert.Equal(0, player.CompleteAffinityCoupleAction(second, followAction).Result);
        clock.Now += TimeSpan.FromMinutes(70);
        Assert.Equal(0, ReportFollow(player, secondCharacter, 4200));
        Assert.Equal(4200ul, Achievement(player, companionGoal).Progress);
        Assert.Equal(0ul, Achievement(player, companionGoal).FinishTime);

        Assert.Equal(0, player.CompleteAffinityCoupleAction(first, followAction).Result);
        clock.Now += TimeSpan.FromMinutes(70);
        Assert.Equal(0, ReportFollow(player, firstCharacter, 4200));
        var completed = Assert.Single(player.DrainGameplayChanges().OfType<SCAchievementCompleteNotify>(),
            message => message.AchievementId == companionGoal);
        Assert.Equal(6000ul, completed.Progress);
    }

    private static TeamData CatalystTeam(ulong uid, uint characterId, params uint[] gems)
    {
        var member = new TeamMemberData { MemberSlotId = 1, InstId = uid, CharacterId = characterId };
        for (var slot = 0; slot < gems.Length; slot++)
            member.GemSlots.Add(new GemSlotData { GemSlotId = (uint)slot + 1, GemItemid = gems[slot] });
        return new TeamData { TeamId = TeamManager.BigWorldTeamId, MemberData = { member } };
    }

    private static Achievement Achievement(Player player, uint id) =>
        Assert.Single(player.AchievementData().AchievementList, row => row.AchievementId == id);

    private static int ReportFollow(Player player, uint character, uint seconds) =>
        player.TriggerGlobalEvent((uint)GlobalEventSub.CharacterFollowMinute, [
            ByteString.CopyFromUtf8(character.ToString(CultureInfo.InvariantCulture)),
            ByteString.CopyFromUtf8(seconds.ToString(CultureInfo.InvariantCulture))
        ]).Result;

    private sealed class FollowClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
