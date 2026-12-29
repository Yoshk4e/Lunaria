using Lunaria.Game.Player;
using Lunaria.Game.Wanted;
using Msg;
using Xunit;

namespace Lunaria.Quest.Tests;

[Collection("quest-gameplay")]
public sealed class WantedBattleAwardTests(QuestGameplayFixture fixture)
{
    private const uint FlawlessNpc = 1143;
    private const uint HordeNpc = 1109;

    [Theory]
    [InlineData(0u, 3)]
    [InlineData(3u, 3)]
    [InlineData(4u, 2)]
    [InlineData(5u, 2)]
    [InlineData(6u, 1)]
    [InlineData(10u, 1)]
    [InlineData(11u, 0)]
    public void FlawlessTiersCapHitsTaken(uint hits, int stars)
    {
        var npc = fixture.Data.Wanted.Npc(FlawlessNpc)!;

        var tiers = fixture.Data.WantedBattleAwards.EarnedTiers(npc, hurtCount: hits, defeatedEnemies: 1);

        Assert.Equal(stars, tiers!.Count);
        Assert.Equal(new uint[] { 10, 5, 3 }.Take(stars), tiers.Select(tier => tier.Count));
    }

    [Theory]
    [InlineData(19u, 0)]
    [InlineData(20u, 1)]
    [InlineData(39u, 1)]
    [InlineData(40u, 2)]
    [InlineData(59u, 2)]
    [InlineData(60u, 3)]
    public void HordeTiersCountDefeatedEnemies(uint kills, int stars)
    {
        var npc = fixture.Data.Wanted.Npc(HordeNpc)!;

        var tiers = fixture.Data.WantedBattleAwards.EarnedTiers(npc, hurtCount: 0, defeatedEnemies: kills);

        Assert.Equal(stars, tiers!.Count);
        Assert.Equal(new uint[] { 20, 40, 60 }.Take(stars), tiers.Select(tier => tier.Count));
    }

    [Theory]
    [InlineData(3u, true)]
    [InlineData(4u, false)]
    public void BattleGrantsConfiguredTierAwardOnce(uint hits, bool earned)
    {
        const uint voucherAward = 111;
        var npc = fixture.Data.Wanted.Npc(FlawlessNpc)!;
        var tiers = fixture.Data.WantedBattleAwards.EarnedTiers(npc, hurtCount: 0, defeatedEnemies: 0)!;
        var topTier = tiers[^1];
        var player = StartFlawlessBattle(npc.Params);
        var report = new CSLeaveBattle {
            BattleType = EBattleType.EnmBattleTypeWanted,
            BattleUid = player.CurrentBattle!.Uid,
            BattleFieldId = npc.Params,
            BattlePlayId = player.CurrentBattle.PlayId,
            BattleResult = EBattleResultType.EnmBattleResultTypeSuccess,
            HurtCount = hits
        };

        // Exercise the award path with an existing voucher award since the client table omits the tier's award IDs.
        topTier.Award.Add(voucherAward);
        try
        {
            var expected = earned ? fixture.Data.Wanted.Award(voucherAward)!.Rule.Amount : 0;
            var before = player.Wanted.ToResource().CoinsCurrent;

            Assert.True(player.LeaveBattle(report).WantedStepCompleted);
            Assert.False(player.LeaveBattle(report).WantedStepCompleted);
            Assert.Equal(before + expected, player.Wanted.ToResource().CoinsCurrent);
        }
        finally
        {
            topTier.Award.RemoveAt(topTier.Award.Count - 1);
        }
    }

    private Player StartFlawlessBattle(uint field)
    {
        const uint entry = 10102;
        const EBattleType battle = EBattleType.EnmBattleTypeWanted;
        var player = new Player(1, fixture.Data);
        player.Roles.Load([new(1, 1, 0, "tester", "", (int)EnmGender.Female, true, 0, 0, 0, null)]);
        Assert.True(player.Roles.SetActive(1));
        player.GrantStarterState();
        player.Wanted.Enter(entry, player.Characters.All.Select(character => character.CharacterId).ToArray());
        var run = player.Wanted.CaptureRun()!;
        var poster = fixture.Data.Wanted.Entry(entry)!.WantedPosterId;
        player.Wanted.Load([], run with {
            Current = new WantedStepSnapshot(EnmWantedStepStatus.EnmWssStart, run.Current.ProcessId, FlawlessNpc, false, [])
        });
        player.Map.Load(fixture.Data.Wanted.Poster(poster)!.MapId, 0, [], [], (0, 0, 0));

        Assert.Equal(0, player.EnterBattle(new CSEnterBattle { BattleType = battle, BattleFieldId = field, BattlePlayId = poster }));
        Assert.Equal(0, player.StartBattle(new CSStartBattle {
            BattleType = battle, BattleFieldId = field, BattleUid = player.CurrentBattle!.Uid
        }));
        return player;
    }
}
