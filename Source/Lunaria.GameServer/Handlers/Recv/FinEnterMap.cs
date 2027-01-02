using Lunaria.GameServer.Net;
using Microsoft.Extensions.Logging;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleFinEnterMap(ILogger<HandleFinEnterMap> logger)
{
    [RequireLogin(Reply = typeof(SCFinEnterMap))]
    [GameHandler(EClientServerCmds.CsFinEnterMap)]
    public async Task OnPacket(NetContext ctx, CSFinEnterMap req)
    {
        var role = ctx.Player.Roles.Active()!;

        if ((ulong)role.Id != req.RoleId)
        {
            await ctx.SendAsync(new SCFinEnterMap { Result = (int)EnmTextCode.EnmTextWrongParam, RoleId = req.RoleId });
            return;
        }

        var code = ctx.Player.Map.FinishEnter();

        if (code != 0)
        {
            logger.LogWarning("fin_enter_map out of order: phase {Phase}", ctx.Player.Map.Phase);
            await ctx.SendAsync(new SCFinEnterMap { Result = code, RoleId = req.RoleId });
            return;
        }

        ctx.Player.ResumeBattleReportDrain();

        var mapId = ctx.Player.Map.MapId;
        logger.LogInformation("world entered: map {MapId}, role {RoleId}", mapId, role.Id);

        var outcomes = ctx.Player.SettleMapArrival(mapId, arrived: true);

        await ctx.SendSnapshotAsync(new SCFinEnterMap {
            Result = 0,
            RoleId = req.RoleId,
            MapId = mapId,
            RoleInfo = ctx.Player.RoleInfo(role),
            UnlockedSavepoints = { ctx.Player.Map.UnlockedSavepoints },
            LastLogoutLocation = ctx.Player.Map.SpawnPosition(),
            CurrentSavepoint = ctx.Player.Map.Savepoint,
            BornPosType = ctx.Player.Map.BornPosType,
            TaskData = ctx.Player.Tasks.ToPlayerTaskData(),
            // The client leaves a scripted map (dungeon, story instance) by travelling to world_map_id, so it names
            // the open-world map the player came from rather than the instance itself.
            WorldMapId = ctx.Assets.Maps.IsScriptedWorld(mapId) && ctx.Player.Map.ReturnPoint is { } origin ? origin.MapId : mapId,
            UnlockedTeleportIdList = { ctx.Player.Map.UnlockedTeleports }
        }).ConfigureAwait(false);

        foreach (var outcome in outcomes)
            await ctx.NotifyAsync(outcome.AllNotifications).ConfigureAwait(false);

        // The demo team of a finished dungeon stays on the field until the client has left its map.
        ctx.Player.ReleaseExpiredTrials();
    }
}
