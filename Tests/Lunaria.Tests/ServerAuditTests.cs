using Lunaria.Game.Battle;
using Lunaria.Game.Characters;
using Lunaria.Game.Mail;
using Lunaria.Game.Player;
using Lunaria.Game.Resources;
using Msg;
using Xunit;

namespace Lunaria.Tests;

[Collection("bundled-gameplay")]
public sealed class ServerAuditTests(BundledGameplayFixture fixture)
{
    [Fact]
    public void LargeStaminaGrant_SaturatesWithoutGoingNegative()
    {
        var player = new Player(1, fixture.Data);
        var now = DateTimeOffset.UtcNow;
        player.Progress.Load(1, 0, 0, 1, now);
        Assert.Equal(0, player.Progress.AddStamina(int.MaxValue, now));
        Assert.Equal(player.Progress.StaminaMax, player.Progress.Stamina);
        Assert.NotEqual(0, player.Progress.AddStamina(1, now));
        Assert.Equal(player.Progress.StaminaMax, player.Progress.Stamina);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void LargeLiquidGrant_FillsTheGaugeInsteadOfEmptyingIt(int element)
    {
        var player = new Player(1, fixture.Data);
        player.Characters.GrantStarter(player.Guid);
        player.Teams.GrantStarter(player.Characters);
        var team = player.Teams.Current;
        var id = player.Teams.CharacterLiquid(team).First().CharaUid;
        uint Value() => player.Teams.CharacterLiquid(team).Single(row => row.CharaUid == id).Value;
        Assert.True(player.Teams.ApplyCharacterLiquid([new() { CharaUid = id, Value = (uint)element }]));
        Assert.Equal((uint)element, Value());
        Assert.True(player.Teams.ApplyCharacterLiquid([new() { CharaUid = id, Value = uint.MaxValue }]));
        Assert.Equal((uint)TeamLiquid.MaxBasisPoints, Value());
        Assert.True(player.Teams.ApplyCharacterLiquid([new() { CharaUid = id, Value = 0 }]));
        Assert.Equal(0u, Value());
    }

    [Fact]
    public void MaximumAchievementIncrement_RemainsFinishedAndDoesNotWrap()
    {
        var player = new Player(1, fixture.Data);
        var achievement = fixture.Data.Achievements.All.First();
        player.Achievements.Reconcile((_, _) => 1, player.UtcNow);
        player.Achievements.Reconcile((_, _) => ulong.MaxValue, player.UtcNow);
        var state = player.Achievements.Save.Achievements.Single(row => row.Id == achievement.Id);
        Assert.Equal(achievement.ProgressTarget, state.Progress);
        Assert.NotEqual(0ul, state.FinishTime);
        Assert.Empty(player.Achievements.Reconcile((_, _) => ulong.MaxValue, player.UtcNow));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpiredMail_CannotPayAttachmentsBeforeTheNextScheduledSweep(bool claimAll)
    {
        var player = new Player(1, fixture.Data);
        player.Mails.Load([
            new MailEntry { MailId = 1, ExpireTime = (uint)DateTimeOffset.UtcNow.AddSeconds(-1).ToUnixTimeSeconds(),
                Items = [new ItemGrant(1, 42)] },
            new MailEntry { MailId = 2, ExpireTime = 0, Items = [new ItemGrant(1, 7)] }
        ]);
        if (claimAll)
        {
            var result = player.ClaimAllMailAttachments();
            Assert.Equal(new uint[] { 2 }, result.ClaimedIds);
            Assert.Equal(7, player.Wallet.Balance(1));
        }
        else
        {
            Assert.NotEqual(0, player.ClaimMailAttachments(1).Code);
            Assert.Equal(0, player.Wallet.Balance(1));
        }
    }

    [Fact]
    public void ReenteringBattle_MustMatchTheWholeIdentity()
    {
        var battles = new BattleManager();
        var type = EBattleType.EnmBattleTypeExpose;
        Assert.Equal(0, battles.Enter(new(type, 123, 10, default, false, false)));
        Assert.Equal(0, battles.Start(type, 123, 0));
        var before = battles.Current;
        Assert.Equal(0, battles.Enter(new(type, 123, 10, default, false, false)));
        Assert.NotEqual(0, battles.Enter(new(type, 123, 11, default, false, false)));
        Assert.Equal(before, battles.Current);
        Assert.NotEqual(0, battles.Enter(new(type, 123, 10, (EnmMonsterFromType)int.MaxValue, false, false)));
        Assert.Equal(before, battles.Current);
    }
}
