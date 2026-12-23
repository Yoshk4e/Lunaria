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

        var previous = await db.BattleLogSegments.Where(row => row.RoleId == role && row.BattleUid == report.BattleUid)
            .OrderByDescending(row => row.SegmentId).FirstOrDefaultAsync();

        if (previous is not null && report.SegmentId <= previous.SegmentId)
            return (int)EnmTextCode.EnmTextBattleVerifySegmentDuplicate;

        if (report.SegmentId != (previous?.SegmentId ?? 0) + 1 || previous?.Final == true)
            return (int)EnmTextCode.EnmTextBattleVerifySegmentOutOfOrder;

        if (previous is not null && report.StartFrame < previous.EndFrame)
            return (int)EnmTextCode.EnmTextBattleVerifyFrameRangeInvalid;

        db.BattleLogSegments.Add(new BattleLogSegment {
            RoleId = role, BattleUid = report.BattleUid, SegmentId = report.SegmentId,
            EndFrame = report.EndFrame, Final = report.Events.Any(value => value.BattleEnd is not null),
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
