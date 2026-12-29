using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleDungeonsFinish
{
    [RequireLogin(Reply = typeof(SCDungeonsFinish))]
    [GameHandler(EClientServerCmds.CsDungeonsFinish)]
    public async Task OnPacket(NetContext ctx, CSDungeonsFinish req)
    {
        var dungeons = ctx.Player.Dungeons;
        if (dungeons.RetryHordeSettlement(req) is { } previous)
        {
            await ctx.SendSnapshotAsync(previous).ConfigureAwait(false);
            return;
        }

        var run = dungeons.Current;
        // The client reads team_lv_before and team_lv_after as world levels (s_CSM_GDSUI_DungeonSettlementUI).
        var worldLevelBefore = ctx.Player.Progress.EarnedWorldLevel;

        var (code, delivery, horde) = ctx.Player.FinishDungeon(
            req.DungeonsId, req.Victory, req.Leave, req.HordeData?.KillCount ?? 0, req.Replay);

        if (code != 0)
        {
            await ctx.SendAsync(new SCDungeonsFinish { Result = code }).ConfigureAwait(false);
            return;
        }

        // The settlement screen shows this run's kills (s_CSM_WDG_ZombieWaveGameplaySystem); the best one stays saved.
        var reply = new SCDungeonsFinish {
            Result = 0,
            ContinuousTimes = run!.ContinuousTimes,
            TeamLvBefore = worldLevelBefore,
            RemainCount = dungeons.RemainingClaims(req.DungeonsId, ctx.Player.UtcNow),
            HordeData = new HordeFinishDataRes { KillCount = req.HordeData?.KillCount ?? 0 }
        };

        if (delivery is not null)
        {
            var rewards = delivery.Credited.Concat(delivery.Stored).ToList();

            reply.RewardList.AddRange(ctx.Player.RewardItems(rewards));

            await ctx.NotifyAsync(delivery.Presentation)
                .ConfigureAwait(false);
        }

        await ctx.NotifyAsync(dungeons.ToDataNotification(ctx.Player.UtcNow))
            .ConfigureAwait(false);

        // The horde panel keeps its best score and claimed stars from SC_HORDE_DATA_NTF
        // (s_CSM_RDS_ZombieWave.OnZombieWaveDataNtf); the full data only arrives at login.
        if (horde is not null)
            await ctx.NotifyAsync(new SCHordeDataNtf {
                    Id = horde.HordeId, KillCount = horde.KillCount, StarAward = horde.StarAward
                })
                .ConfigureAwait(false);

        // Clearing a world level boss completes the quest that raises the world level, so settle it before reading the
        // new level. Its notifications still follow the reply.
        var outcomes = ctx.Player.TasksBootstrapped ? ctx.Player.SettleServerTargets() : [];
        reply.TeamLvAfter = ctx.Player.Progress.EarnedWorldLevel;
        if (horde is not null) dungeons.SaveHordeSettlement(req, reply);
        await ctx.SendSnapshotAsync(reply).ConfigureAwait(false);

        foreach (var outcome in outcomes)
            await ctx.NotifyAsync(outcome.AllNotifications).ConfigureAwait(false);
    }
}
