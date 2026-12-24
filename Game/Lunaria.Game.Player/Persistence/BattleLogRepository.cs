using Google.Protobuf;
using Lunaria.Game.Player.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Msg;

namespace Lunaria.Game.Player.Persistence;

public sealed class BattleLogRepository(IDbContextFactory<GameDbContext> factory)
{
    public async Task<int> AppendAsync(long role, CSBattleLogReport report)
    {
        await using var db = await factory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var segments = db.BattleLogSegments.Where(row => row.RoleId == role && row.BattleUid == report.BattleUid);
        var previous = await segments.SingleOrDefaultAsync(row => row.SegmentId == report.SegmentId);

        if (previous is not null)
            return report.Equals(CSBattleLogReport.Parser.ParseFrom(previous.Payload))
                ? (int)EnmTextCode.EnmTextBattleVerifySegmentDuplicate
                : (int)EnmTextCode.EnmTextInvalidArgs;

        var final = report.Events.Any(value => value.BattleEnd is not null);
        var finalId = await segments.Where(row => row.Final).Select(row => (uint?)row.SegmentId).SingleOrDefaultAsync();

        // Retries and pipelined uploads may fill gaps after the final segment arrives.
        if (finalId is {} end && (report.SegmentId > end || final)
            || final && await segments.AnyAsync(row => row.SegmentId > report.SegmentId))
            return (int)EnmTextCode.EnmTextInvalidArgs;

        db.BattleLogSegments.Add(new BattleLogSegment {
            RoleId = role, BattleUid = report.BattleUid, SegmentId = report.SegmentId,
            EndFrame = report.EndFrame, Final = final,
            Payload = report.ToByteArray(), ReceivedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return 0;
    }

    public async Task<bool> HasReportAsync(long role, ulong uid)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.BattleLogSegments.AnyAsync(row => row.RoleId == role && row.BattleUid == uid);
    }
}
